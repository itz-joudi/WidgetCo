# Data design: WidgetCo cloud database architecture

This document explains **which data store holds which data, why, how it is keyed and partitioned, how much
throughput it gets, and how it scales**. Every number marked *measured* comes from the deployment on Azure on
15 Nov 2026 (raw data and queries: [MEASUREMENTS.md](MEASUREMENTS.md)). The physical design is declared as code in
[infra/](../infra/) and, for local development, in
[CosmosContainers.cs](../src/WidgetCo.Infrastructure/Cosmos/CosmosContainers.cs) and the
[EF Core configuration](../src/WidgetCo.Infrastructure/Sql/Configurations/CatalogConfigurations.cs).

## 1. Polyglot persistence: one store per kind of data

The scenario describes five kinds of data with very different shapes and access patterns. Putting them all in one
database would force one compromise on all of them, so each gets the store that fits it:

| Scenario fact | Data | Store | Main reason |
|---|---|---|---|
| S1 order placement is the peak-hour bottleneck | orders | **Cosmos DB for NoSQL** `orders` | Horizontally scalable writes, single-digit-ms point reads, throughput adjustable per container |
| S1 | order commands | **Queue Storage** `orders-place`, `orders-ship` | Absorbs peaks (queue-based load leveling) so Cosmos is sized for the average, not the spike |
| S2 orderDate + shippedDate give the "order processed" metric | metric read model | **Cosmos DB** `order-processing` | Pre-computed per order by the change feed; aggregated per day inside one partition |
| S3 user info is shared with another department | users | **Table Storage** `Users` | Separate store and access boundary; cheap key-value point lookups |
| S4 product specs in a traditional SQL database | catalog | **Azure SQL Database** | Relational data (categories, products, image metadata), constraints, transactions |
| S5 product images are stored | image bytes | **Blob Storage** `product-images` | Cheap object storage; the API hands out links instead of streaming bytes |
| S6 anonymous reviews, analysed later by marketing | reviews | **Cosmos DB** `reviews` | Schema-flexible documents, read per product, ready for analytical export |

```mermaid
flowchart LR
    API[Web API] -->|EF Core, managed identity| SQL[(Azure SQL<br/>catalog)]
    API -->|SAS links| BLOB[(Blob<br/>product-images)]
    API -->|point query| TABLE[(Table<br/>Users)]
    API -->|send only| Q[[Queue<br/>orders-place / orders-ship]]
    API -->|point reads, queries| COS[(Cosmos DB<br/>orders, order-processing, reviews)]
    Q --> FN[Functions] -->|create / replace / upsert| COS
    COS -->|change feed| FN
```

## 2. Azure Cosmos DB for NoSQL (orders, read model, reviews)

### 2.1 Account and throughput allocation

| | PoC (deployed) | Production (proposal) |
|---|---|---|
| Account | **Free tier** (first 1000 RU/s + 25 GB free), single region Italy North, Session consistency | Same account type, second read region if customers are outside the EU |
| Throughput | One **shared** database `widgetco` at **1000 RU/s** for all containers; account cap `totalThroughputLimit: 1000`, so it can never exceed the free amount | `orders`: **dedicated autoscale, max 2,000 RU/s** (scales 200–2,000, see section 7); `order-processing` + `reviews` + `leases`: shared autoscale database max 1,000 RU/s |
| Auth | Microsoft Entra ID only (`disableLocalAuth: true`), data-plane RBAC per managed identity | Same |

Why **shared** throughput in the PoC: the free tier gives 1000 RU/s per account, and a shared database lets all
four containers use that pool (a dedicated container needs at least 400 RU/s manual or 1,000 autoscale max).
Why **dedicated autoscale** for `orders` in production: orders are the only container with a pronounced peak;
autoscale scales between 10% and 100% of the configured maximum and bills per hour on the highest RU/s used, so
outside peak hours it costs a tenth ([Cosmos DB limits](https://learn.microsoft.com/azure/cosmos-db/concepts-limits)).
Dedicated throughput also stops a burst of order writes from starving review or metrics reads.

**Consistency: Session.** A client always reads its own writes (a customer sees the order they just loaded), and
reads cost 1 RU per KB. Strong/bounded staleness would double read RUs and are not needed: there is one write region.

### 2.2 Container `orders`: partition key `/customerId`

| Access pattern | Frequency | Operation | Measured RU |
|---|---|---|---|
| Store a placed order (`ProcessPlaceOrder`) | 1x per order | create, pk known | **6.67** |
| Get one order (`GET /customers/{c}/orders/{o}`, ship pre-check) | several per order | **point read** (id + pk) | **1.00** |
| Mark shipped (`ProcessShipOrder`) | 1x per order | point read + replace with `If-Match` ETag | 1.00 + **10.67** |
| "My orders" (`GET /customers/{c}/orders`) | per customer visit | single-partition query, `ORDER BY orderDate DESC`, continuation token | **3.29** |
| Change feed for the read model | continuous | ReadFeed | (see 2.6) |

**Why `/customerId`:**
- **High cardinality**: one value per customer, so writes spread evenly over all physical partitions; there is no
  "current day" or "status" key that every write would hit.
- **Every query is single-partition**: both "get order" and "my orders" always know the customer id (it is in the
  route on purpose), so no query fans out over partitions.
- **Far below the limits** of one logical partition (20 GB storage, 10,000 RU/s): even a customer with 10,000
  orders of ~1 KB uses 10 MB.

**Rejected alternatives:** `/id` (perfect spread, but "my orders" becomes a cross-partition query on every
partition); `/orderDate` or `/status` (low cardinality, and all of today's writes land on one hot partition);
a `customers` container with embedded orders (unbounded document growth, the 2 MB item limit).

**Document design:** lines and shipping address are **embedded** (always read with the order, never alone, bounded
to 20 lines), and product name and unit price are **snapshotted** at order time, because a later price change in
the catalog must not change what the customer paid. Only `customerId` refers to the user store (see section 4).

```json
{ "id": "01a1e0b5-a4af-7975-9ca6-2f3d5979334c", "customerId": "2c4ad8f7-01ac-4bf4-b4b2-51d049d713ad",
  "type": "order", "schemaVersion": 1, "status": "Shipped",
  "orderDate": "2026-11-15T19:36:44.12+00:00", "shippedDate": "2026-11-15T19:37:06.72+00:00",
  "shippingAddress": { "street": "Bijdorplaan 15", "city": "Haarlem", "postalCode": "2015CE", "country": "NL" },
  "lines": [ { "productId": "ffca1a31-...", "productName": "Widget Mini", "unitPrice": 9.95, "quantity": 1 },
             { "productId": "981cf381-...", "productName": "Widget Case", "unitPrice": 12.95, "quantity": 2 } ],
  "total": 35.85 }
```

`schemaVersion` lets the document format evolve. Dates are stored in UTC so `ORDER BY orderDate` sorts correctly.

**Indexing policy (opt-in):** exclude `/*`, include only `/customerId/?`, `/orderDate/?`, `/status/?`. Every
indexed path is updated on every write, so leaving lines and address unindexed makes each create and replace
cheaper; new properties are also not indexed by accident. Order ids are GUID v7 (time-ordered, handy for
debugging); the partition key is hashed, so time-ordered ids do not create a hot spot in Cosmos.

**Concurrency and idempotency:** `ProcessPlaceOrder` uses the order id chosen by the API, so a duplicate queue
delivery gets **409 Conflict** from Cosmos and is reported as "already existed" instead of creating a second order.
`ProcessShipOrder` replaces with the **ETag** it read; if someone changed the order in between, Cosmos answers 412,
the handler throws and the queue retries with fresh data.

### 2.3 Container `order-processing` (CQRS read model): partition key `/shippedDay`

The metric from scenario S2 is `shippedDate - orderDate`. Computing it on demand would mean scanning orders across
all customer partitions. Instead the **change feed** of `orders` triggers `ProjectOrderProcessing`, which writes one
small document per shipped order with the processing time **pre-computed**:

```json
{ "id": "01a1e0b5-...", "shippedDay": "2026-11-15", "orderId": "01a1e0b5-...",
  "orderDate": "...", "shippedDate": "...", "processingMinutes": 0.37 }
```

| Access pattern | Operation | Measured RU |
|---|---|---|
| Project a shipped order | upsert (id = orderId, so replays overwrite the same item) | **5.90** |
| Metrics for one day | single-partition `SELECT COUNT(1), AVG(), MIN(), MAX()` | **2.27–2.57** (21 docs) |
| Metrics for N days | N single-partition queries in parallel (N capped at 31) | N x ~2.5 |

**Why `/shippedDay`:** the metric is always asked per day or for a date range, so one day = one partition and a
range is a small, bounded fan-out. **Why one document per order instead of one counter per day:** a daily counter
would be a single document that every shipment updates, creating write conflicts (ETag retries) on one hot item,
and a replayed change-feed event would count twice. With one document per order, writes never conflict and replays
are harmless. The overall average is weighted by the number of orders per day
([handler](../src/WidgetCo.Application/Orders/Queries/GetOrderProcessingMetrics/GetOrderProcessingMetricsHandler.cs)).

**Known limit (hot partition by design):** all shipments of one day write to the same logical partition. That is
fine up to 10,000 RU/s / 5.9 RU ≈ **1,700 shipments per second** and 20 GB per day (≈ 60 million documents of
~300 bytes). Above that, the fix is a **synthetic key** `"{shippedDay}-{hash(orderId) % 10}"` (10 buckets per day,
10 parallel queries per day) or a hierarchical key. A second limit: the aggregate cost grows with the number of
documents in the day partition. For past days the numbers never change, so production would add a nightly rollup
that stores one summary document per finished day (1 RU point read), keeping the live aggregate only for today.

### 2.4 Container `reviews`: partition key `/productId`

| Access pattern | Operation | Measured RU |
|---|---|---|
| Post a review | create | **6.67** |
| Reviews of a product, newest first, page by page | single-partition query `ORDER BY createdUtc DESC`, continuation token | **2.85–2.95** per page |

**Why `/productId`:** reviews are always shown for one product, so the listing never fans out. **Anonymity by
design:** the document has no user id, e-mail or IP address, and the domain rejects reviews that contain an e-mail
address ([Review.cs](../src/WidgetCo.Domain/Reviews/Review.cs)). Data that is not stored cannot leak (GDPR data
minimisation). **Hot-partition risk:** a viral product concentrates reads and writes on one partition. Reads are
cheap (~3 RU per page) and the API can cache the first page; if one product ever approaches the 20 GB / 10,000 RU/s
limit, the container moves to the hierarchical key `/productId` + `/yearMonth` (the `yearMonth` field is already
stored). **Indexing:** `/productId/?`, `/createdUtc/?`, `/rating/?` only; the review text (`body`) is not indexed.

**Marketing analytics (S6, later stage):** analysing all reviews is a cross-partition, scan-heavy workload that
should not consume the shop's RUs. Options: enable the Cosmos **analytical store** / **Microsoft Fabric mirroring**
(column store, no RU cost for analytics), or export through the change feed. The document already holds
`productId`, `rating`, `createdUtc`, `yearMonth`, `title` and `body`, which is what such an analysis needs.

### 2.5 Container `leases`

Bookkeeping for the change-feed trigger: per partition range it stores how far the feed has been processed, so
several Function instances can share the work and resume after a restart. Created by Bicep, not by the app
(`CreateLeaseContainerIfNotExists = false`; with data-plane RBAC the app cannot create containers anyway).

### 2.6 Measured: where the RUs actually go

Whole account over the test window (Azure Monitor metric `TotalRequestUnits`):

| Container | RU | Share |
|---|---|---|
| orders (create 140, replace 224, read 85, change feed 91) | 540 | 45% |
| order-processing (upserts) | 124 | 10% |
| reviews | 33 | 3% |
| **leases** (change-feed bookkeeping) | **445** | **37%** |
| metadata | 61 | 5% |
| **Total** | **1,203** | |

The change-feed trigger itself (leases 445 + ReadFeed 91 = 536 RU, ~45%) cost **more than all order writes**
(create 140 + replace 224 = 364 RU) in this window. That overhead is time-based, not per order: at real order volumes its share becomes small, but it is a
fixed background cost. Levers: a longer `FeedPollDelay` (fresher metrics vs. fewer RUs), and fewer physical
partitions per lease.

## 3. Azure SQL Database (product catalog)

**Why SQL:** the scenario says the specs live in a "traditional SQL database", and the catalog is relational:
categories, products, image metadata, with foreign keys and constraints. It is read-heavy and changes rarely.

| | |
|---|---|
| Tier (PoC) | General Purpose **serverless**, **free offer** (100,000 vCore-seconds + 32 GB per month, [docs](https://learn.microsoft.com/azure/azure-sql/database/free-offer)); auto-pause after 1 idle hour; when the free amount is used up the database pauses instead of billing |
| Auth | Entra ID only; the API's managed identity is a contained user with `db_datareader` + `db_datawriter` (no DDL) |
| Tables | `Categories(Id, Name UNIQUE)`, `Products(Id, CategoryId FK, Name, Description, Specifications JSON, Price decimal(18,2), IsActive, RowVersion)`, `ProductImages(Id, ProductId FK, BlobName, ContentType, SizeBytes, CreatedUtc)` |
| Constraints | `CK_Products_Price_Positive`, `CK_Products_Specifications_IsJson` (`ISJSON = 1`), `CK_ProductImages_Size` (1 B–5 MB): the database enforces the rules too (defence in depth) |
| Indexes | **`IX_Products_CategoryId_IsActive` INCLUDE (Name, Price)**: a covering index for the listing; the listing DTO has exactly these columns, so the query never touches the base table. Unique index on `Categories.Name` |
| Specifications | JSON column instead of an entity-attribute-value table: specs differ per product type and are always read as a whole |
| Concurrency | `rowversion` (shadow property in EF Core, not in the domain model). `PUT /products/{id}` must send the version from `GET`; a stale version gives 409 |
| Reads | `AsNoTracking`, projection straight to DTOs, **paging mandatory** (page size ≤ 50), stable `ORDER BY Name, Id` |

**Scaling story:**
1. **Caching first** (implemented): product lists are cached for 30 s and "product exists" for 5 min
   ([CachedProductReadRepository](../src/WidgetCo.Infrastructure/Sql/SqlProductRepositories.cs)). Browsing traffic,
   the bulk of the shop's reads, mostly never reaches SQL. With several API instances: Azure Cache for Redis.
2. **Vertical scaling**: serverless scales between min and max vCores automatically; beyond that a larger
   provisioned tier, or Hyperscale.
3. **Read scale-out**: Business Critical / Hyperscale offer readable secondary replicas for catalog reads.
4. **Sharding** with the Elastic Database tools is possible, but **not needed**: even 100,000 products with
   specs are well under 1 GB, and writes are rare. Sharding would add cross-shard queries for the listing for no
   benefit. The order traffic that does need horizontal scale is in Cosmos DB.

The order hot path reads SQL once per order (prices of at most 20 products, `WHERE Id IN (...)`, no tracking).

## 4. Azure Table Storage (users, shared with another department)

**Why a separate store (S3):** Wiley and Co shares user information with another department. Keeping users in their
own table, behind their own port
([IUserDirectory](../src/WidgetCo.Application/Ports/CatalogPorts.cs)), gives a clean **access boundary**: the
other department can get the role **Storage Table Data Reader scoped to the `Users` table only**
([roles.bicep](../infra/modules/roles.bicep), parameter `usersTableReaderPrincipalId`), without any access to
orders, the catalog or reviews. RBAC is preferred over a SAS token here: it can be revoked per identity and is
audited. The shop stores only `customerId` in orders, plus an address **snapshot** (an order must keep the address
it was shipped to, even if the customer moves).

**Key design:** `PartitionKey = userId`, `RowKey = "profile"`. Every lookup is a **point query** (PartitionKey +
RowKey), the cheapest and fastest Table operation. User ids are **random GUIDs (v4)**: Table Storage partitions by
key *range*, so time-ordered ids would put every new user at the end of the range on the same partition server
(the "append-only" anti-pattern). Targets: 2,000 entities/s per partition and 20,000 transactions/s per account
([Table targets](https://learn.microsoft.com/azure/storage/tables/scalability-targets)); with one user per
partition, no partition ever comes close.

**Trade-off:** with `PartitionKey = userId`, "is this e-mail address already registered?" cannot be answered
cheaply. A production version would add an index row (`PartitionKey = normalised e-mail`). In production the user
store would most likely be the conglomerate's identity platform (Microsoft Entra ID / External ID); because the
shop only depends on `IUserDirectory`, that swap would not touch any business code.

## 5. Azure Blob Storage (product images)

- Container `product-images`, **private**. Blob name `{productId}/{imageId}{ext}`: both ids are random GUIDs, so
  names are spread over the whole key range (Blob Storage also partitions by name), and all images of one product
  share a prefix (easy to list or delete).
- SQL stores only `BlobName`, `ContentType` and `SizeBytes`. Never bytes in SQL (bloats the database and its backups).
- Upload: `POST /api/products/{id}/images`, jpeg/png/webp only, ≤ 5 MB. The file extension comes from the validated
  content type, never from the client's file name. Writing to two stores without a distributed transaction:
  domain rules are checked first, and if the SQL save fails the blob is **deleted again** (compensating action).
- Download: the API returns a **15-minute, read-only user-delegation SAS** (signed through Entra ID; the account
  has no usable keys). Clients download straight from Blob Storage, so the API never streams image bytes.
  *Measured*: download with SAS 200, without SAS refused.
- Hot tier; lifecycle rule moves images not modified for 180 days to Cool. Production: Azure Front Door / CDN in
  front of the container.

## 6. Azure Queue Storage (CQRS write side, load leveling)

| | |
|---|---|
| Queues | `orders-place`, `orders-ship` (+ `-poison` queues created by the Functions host) |
| Messages | Small JSON contracts with `messageVersion` ([OrderMessages.cs](../src/WidgetCo.Application/Orders/Messages/OrderMessages.cs)); an order with 20 lines is ~3 KB, far below the 64 KiB limit |
| Delivery | **At least once**: every handler is idempotent (create by fixed id, same-timestamp replays, upsert) |
| Retries | `maxDequeueCount: 5`, `visibilityTimeout: 10 s`; then the message goes to the poison queue for inspection |
| Throttle | `host.json`: `batchSize 16` + `newBatchThreshold 8` = max 24 messages in flight per instance; Flex `maximumInstanceCount: 40` |
| Targets | **2,000 messages/s per queue**, 20,000/s per account for 1 KiB messages ([Queue targets](https://learn.microsoft.com/azure/storage/queues/scalability-targets)) |

**Why a queue between API and database:** at peak hours the API only validates, looks up prices and enqueues.
*Measured*: `POST /api/orders` takes **16.8 ms** on the server (p50). The Functions drain the queue at a rate the
database can sustain, so the database is sized for the average peak-hour rate instead of the momentary spike, and a
spike makes the queue longer instead of making checkout fail. `orderDate` and `shippedDate` are stamped by the API at
request time and travel in the message, so a backlog does not distort the "order processed" metric.

**When one queue is not enough:** above ~2,000 orders/s, split into N queues by `hash(customerId) % N` (one
trigger per queue), or move to Service Bus / Event Hubs (partitioned, higher throughput, sessions).

## 7. Peak-load calculation

The scenario gives no numbers, so these are explicit **assumptions** (change them and the formulas still hold):

| Assumption | Value |
|---|---|
| Sustained order rate in the peak hour, `P` | 50 orders/s (180,000 orders in that hour) |
| Flash bursts, `B` | 500 orders/s for 2 minutes |
| Customer reads per order (2 status point reads + 1 "my orders" query) | 2 x 1.00 + 3.29 = **5.29 RU** |
| Shipping rate during warehouse hours, `S` | 20 orders/s |

Measured costs: create **6.67 RU**, ship **12.67 RU** (pre-check 1 + read 1 + replace 10.67), projection **5.90 RU**.

**Without a queue** (orders written synchronously, the database must absorb the burst):

`B x (6.67 + 5.29) + S x (12.67 + 5.90) = 500 x 11.96 + 20 x 18.57 = 5,980 + 371 ≈ 6,350 RU/s`

Any second above that capacity returns 429 and a failed checkout.

**With the queue** (Functions drain at a chosen rate `D = 100 orders/s`, which is 2x the sustained peak):

`D x (6.67 + 5.29) + S x 18.57 = 100 x 11.96 + 371 ≈ 1,570 RU/s` → **autoscale max 2,000 RU/s** on `orders`
(scales 200–2,000 RU/s; it bills at 200 RU/s outside peak hours).

- Backlog during a burst: `(500 - 100) x 120 s = 48,000` messages (enqueue rate 500/s < 2,000/s per-queue target).
- Time to drain after the burst: `48,000 / (D - P) = 48,000 / 50 ≈ 16 minutes`. Customers get `202 Accepted`
  immediately; the order appears in "my orders" within that window (eventual consistency, a deliberate trade-off).
- Physical partitions: one physical partition serves up to 10,000 RU/s, so 2,000 RU/s needs no split for throughput.
  Storage: ~1 KB per order; 10 million orders/year ≈ 10 GB + index, far below any limit.

**Result: the queue cuts the required peak throughput from ~6,350 to ~1,570 RU/s (about 4x less).** Autoscale
bills on the highest RU/s per hour, so peak cost drops by roughly the same factor.

**PoC on the free tier (1000 RU/s):** with only order creates the Functions could store about 1000 / 6.67 ≈ **150
orders/s**; with the full mix above (`D x 11.96 + 371 ≤ 1000`) the drain rate is about **50 orders/s**. Anything more simply waits in the
queue; the Cosmos SDK also retries 429 responses automatically.

## 8. Summary of scaling and sharding per store

| Store | Partitioning / sharding | Scales by | Limit that matters first | Next step |
|---|---|---|---|---|
| Cosmos `orders` | hash of `/customerId`, automatic physical splits | RU/s (autoscale), automatic partition splits | none at the assumed load | multi-region reads |
| Cosmos `order-processing` | `/shippedDay` (1 partition per day) | RU/s | 10,000 RU/s per day partition (≈1,700 shipments/s) | synthetic key `day-bucket`, nightly rollups |
| Cosmos `reviews` | `/productId` | RU/s | one viral product (20 GB / 10,000 RU/s) | hierarchical key `/productId,/yearMonth`, cache first page |
| Azure SQL | none (single database) | vCores, caching, read replicas | CPU at very high browse rates (mitigated by cache) | Redis, Hyperscale; sharding not needed |
| Table `Users` | `PartitionKey = userId` (range, random GUID) | automatic partition load balancing | 20,000 tx/s per account | separate account per department / Entra ID |
| Blob | name ranges, random GUID prefix | automatic | per-blob request rate (CDN) | Front Door / CDN |
| Queue | one queue per command type | Function instances (`maximumInstanceCount`) | 2,000 msg/s per queue | N queues by customer hash, or Service Bus |
