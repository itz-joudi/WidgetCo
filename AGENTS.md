# Project Brief for the AI Code Assistant
## WidgetCo Online Store: Cloud Databases Proof of Concept (Assignment I)

> **How to use this file:** put it in the repository root (you can also name it `AGENTS.md`, `CLAUDE.md` or `.github/copilot-instructions.md`, depending on which assistant you use). The assistant should read it before every task.

---

## 0. Your role and the rules

You are helping a student build a **proof of concept (PoC)** for a university course called *Cloud Databases* (minor Cloud Computing). The goal is a grade of **9 or higher out of 10**. The student must be able to **explain and defend every design decision**, so:

1. **Work one milestone at a time** (section 9). Don't generate the whole solution in one go.
2. **After each milestone, write a short plain-language summary**: what was built, why, and which rubric item it serves.
3. **Explain non-obvious decisions in code comments**, especially partition keys, queue usage, idempotency and the CQRS split.
4. **Ask before adding any NuGet package** that isn't listed in section 8.
5. **Never put secrets in the repo.** Use `dotnet user-secrets`, git-ignored `local.settings.json`, or Azure app settings / Key Vault.
6. Keep it a **PoC**: no frontend, no authentication system, no over-engineering. Make the parts the rubric grades excellent and keep everything else simple.

### Hard technical constraints
- **.NET 10 (LTS)** for every project. (.NET 8 and 9 reached end of support on 10 Nov 2026.)
- **Azure Functions must use the isolated worker model** (`Microsoft.Azure.Functions.Worker.*`). **Never** use the in-process model (`Microsoft.Azure.WebJobs.*`, `FunctionsStartup`). It reached end of support on 10 Nov 2026.
- C# with `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>` and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` in the src projects.
- Every I/O method is `async` and takes a `CancellationToken`.
- **No Azure SDK types in `Domain` or `Application`.** They only exist in `Infrastructure`, `Api` and `Functions`.

---

## 1. The assignment (verbatim summary)

Widget and Co is moving its webshop from a local ISP to Azure. The site is popular and gets **heavy load at peak hours**. **Placing orders has been the main cause of slow performance.**

Facts from the scenario that the design **must** address (graders check these):

| # | Scenario fact | What the design must do |
|---|---|---|
| S1 | Heavy traffic at peak hours, order placing is the bottleneck | Load-level order placement with **Azure Queue Storage**; store orders in a horizontally scalable store (Cosmos DB) |
| S2 | `orderDate` is stored; `shippedDate` is stored after shipping; together they give the **"order processed" metric** | Domain model holds both dates; a **read model** precomputes processing time; a query endpoint returns the metric |
| S3 | Widget and Co belongs to Wiley and Co; **user info is shared with another department** | Users live in a **separate store behind their own interface/boundary**, shareable read-only without exposing shop data. Orders keep only `customerId` plus an address snapshot |
| S4 | Product specs are in a **traditional SQL database** | **Azure SQL Database** with EF Core for products and categories |
| S5 | **Product images** are stored too | **Azure Blob Storage**, with only the blob name/metadata in SQL. Never binary data in SQL |
| S6 | Forum with **anonymous** product reviews; marketing will **analyse** them later | **Cosmos DB** `reviews` container partitioned by product, **no personal data stored**, and a schema ready for later analytics |

Required by the assignment: **C# Web API + at least 2 Azure Functions**. No frontend.

---

## 2. Grading rubric (100 points) and how this design earns it

| Rubric item | Pts | How we earn it (must be visible in code **and** in `docs/`) |
|---|---|---|
| **Cloud Database Architecture**: scalable data services, resource allocation, throughput (keys, shards) | **45** | Polyglot persistence with a documented reason per store; explicit partition key / row key design per container and table based on access patterns; RU/s and throughput allocation (free tier now, autoscale in production); measured RU charges; indexing policy; hot-partition analysis; scaling and sharding story per store |
| **N-tier**: Data tier, Business tier (service layer, validation, business rules); Azure Functions (≥2) | 10 | Separate projects for Domain / Application (business) / Infrastructure (data) / Api; FluentValidation validators; business rules in Domain entities; **3 Azure Functions** |
| **Loosely coupled**: independent services, testable (mocks/stubs) | 20 | Interfaces (ports) in Application, implementations in Infrastructure; DI everywhere; Api and Functions only talk to each other through queue messages; unit tests with NSubstitute; API tests with stubbed infrastructure |
| **CQRS**: separate reads and writes; mediator pattern; Azure Queue integration | 25 | `ICommand<T>` / `IQuery<T>` markers on top of MediatR; separate `Commands/` and `Queries/` folders; separate read and write repositories; write path through **Azure Queue Storage**; read model built by a change-feed Function |

---

## 3. Architecture overview

```mermaid
flowchart LR
    Client[(HTTP client / .http file)] --> API[WidgetCo.Api<br/>ASP.NET Core Web API]

    subgraph Business["Application (business tier)"]
      MED[Mediator<br/>Commands / Queries<br/>Validation behavior]
    end

    API --> MED

    MED -- PlaceOrder / ShipOrder --> Q1[[Queue: orders-place]]
    MED -- ShipOrder --> Q2[[Queue: orders-ship]]
    MED -- products --> SQL[(Azure SQL<br/>Products, Categories, ProductImages)]
    MED -- images --> BLOB[(Blob Storage<br/>product-images)]
    MED -- users --> TABLE[(Table Storage<br/>Users)]
    MED -- reviews --> COSR[(Cosmos: reviews<br/>pk /productId)]
    MED -- read orders --> COSO
    MED -- read metrics --> COSM

    Q1 --> F1[Function: ProcessPlaceOrder<br/>QueueTrigger]
    Q2 --> F2[Function: ProcessShipOrder<br/>QueueTrigger]
    F1 --> COSO[(Cosmos: orders<br/>pk /customerId)]
    F2 --> COSO
    COSO -- change feed --> F3[Function: ProjectOrderProcessing<br/>CosmosDBTrigger]
    F3 --> COSM[(Cosmos: order-processing<br/>read model, pk /shippedDay)]
```

**Write path for an order (the bottleneck in the scenario):**
1. `POST /api/orders` → `PlaceOrderCommand` → validation (customer exists, products exist, quantities valid) → prices are looked up **server-side** in SQL, never trusted from the client → `OrderId = Guid.CreateVersion7()` → message to `orders-place` → **`202 Accepted`** with `Location: /api/customers/{customerId}/orders/{orderId}`.
2. `ProcessPlaceOrder` (QueueTrigger) → `PersistOrderCommand` → `Order` saved in Cosmos `orders`. **Idempotent**: a duplicate delivery gives a 409 Conflict, which is treated as success. After 5 failed attempts the message goes to `orders-place-poison`.
3. `POST /api/customers/{customerId}/orders/{orderId}/ship` → `ShipOrderCommand` → message to `orders-ship` → `202`.
4. `ProcessShipOrder` → `MarkOrderShippedCommand` → point read → `order.MarkShipped(utcNow)` (domain rule) → replace with **ETag optimistic concurrency**.
5. `ProjectOrderProcessing` (Cosmos change feed on `orders`) → for shipped orders, upsert `{ id: orderId, shippedDay, orderDate, shippedDate, processingMinutes }` into `order-processing`.
6. `GET /api/metrics/order-processing?from=2026-11-01&to=2026-11-15` → reads the read model one day-partition at a time and returns avg/min/max/count per day.

**Why the queue:** at peak hours the API only validates and enqueues (cheap and fast). The Functions drain the queue at a rate the database can handle (**queue-based load leveling**). Write throughput to Cosmos is smoothed instead of spiking. Put this explanation in the docs.

---

## 4. Data design (the 45-point part, so be precise)

For **every** store, document in `docs/DATA-DESIGN.md`: *why this store*, *access patterns*, *key design*, *throughput/capacity*, *scaling and sharding*, *trade-offs*.

### 4.1 Azure SQL Database: product catalog (S4)
- **Why:** the scenario says it's relational/"traditional SQL". The catalog is relational (categories, specs), read-heavy and low-write.
- **Tier:** General Purpose **serverless**, Azure SQL **free offer** (100,000 vCore-seconds/month, auto-pause).
- **Tables:** `Categories(Id, Name)`, `Products(Id uniqueidentifier, CategoryId, Name, Description, Specifications nvarchar(max) JSON, Price decimal(18,2), IsActive, RowVersion rowversion)`, `ProductImages(Id, ProductId, BlobName, ContentType, SizeBytes, CreatedUtc)`.
- **Indexes:** `IX_Products_CategoryId_IsActive` (INCLUDE Name, Price) for the listing query; unique index on `Categories.Name`.
- **Reads:** `AsNoTracking()`, projection to DTOs, **paging is mandatory** (`page`, `pageSize` ≤ 50).
- **Concurrency:** `RowVersion` for optimistic concurrency on product updates.
- **Scaling story (docs):** read-heavy → caching (`IMemoryCache` in the PoC, Azure Cache for Redis in production), read scale-out replicas, vertical vCore scaling; sharding via elastic database tools is possible but not needed for a catalog of this size. Say so and explain why.
- EF Core migrations plus a seed of about 20 products in 3 categories.

### 4.2 Azure Blob Storage: product images (S5)
- Container `product-images` (**private**). Blob name: `{productId}/{imageId}{ext}`. The GUID-based prefix spreads load across partitions.
- SQL stores only `BlobName`, `ContentType` and `SizeBytes`.
- Upload: `POST /api/products/{id}/images` (multipart). Validate content type (jpeg/png/webp) and size (≤ 5 MB).
- Reading: the API returns **short-lived read-only SAS URLs** (e.g. 15 min), so the API never streams image bytes.
- Docs: hot access tier, CDN / Azure Front Door in production, lifecycle policy for old images.

### 4.3 Azure Table Storage: users (S3)
- **Why:** user data is shared with another department. It's kept in a **separate store with its own boundary** (`IUserDirectory`) so the other department can get **read-only access (table-scoped SAS)** without touching shop data. Key-value lookups by id are cheap and fast in Table Storage.
- Table `Users`: **PartitionKey = `userId`**, **RowKey = `"profile"`**. Every lookup is a point query (fastest and cheapest). Properties: `DisplayName`, `Email`, `Street`, `City`, `PostalCode`, `Country`, `CreatedUtc`.
- Orders store only `customerId` plus an **address snapshot** (denormalised on purpose: an order must keep the address it was shipped to).
- Docs: mention that in production this would likely be the conglomerate's identity service (e.g. Microsoft Entra), plus GDPR / least privilege.

### 4.4 Azure Cosmos DB for NoSQL: orders, read model, reviews (S1, S2, S6)
- **Account:** free tier (1000 RU/s plus 25 GB free) with **one shared-throughput database `widgetco` at 1000 RU/s** holding all containers. Free tier can't be combined with serverless. If free tier isn't offered on the subscription, use **serverless** and say so in the docs.
- **Production allocation (docs only):** `orders` gets **dedicated autoscale throughput** (e.g. max 10,000 RU/s, scales down to 10% outside peak hours); the others stay on shared throughput.

| Container | Partition key | Why this key | Main access patterns |
|---|---|---|---|
| `orders` | `/customerId` | High cardinality, evenly spread writes; "my orders" and "get order" are **single-partition**; one customer never comes near the 20 GB / 10,000 RU/s logical-partition limit | Point read `(id, customerId)`; list by customer, sorted by `orderDate` DESC |
| `order-processing` (read model) | `/shippedDay` (`yyyy-MM-dd`) | Metric queries ask "per day / date range", so each day is one partition and a range of N days is N single-partition queries. One document per order (id = orderId), so there are **no write conflicts** on a counter doc | Avg/min/max processing time per day |
| `reviews` | `/productId` | Reviews are always read per product, so listing is single-partition. Popular products could get hot: discuss this, and mention hierarchical partition keys `/productId` + `/yearMonth` as the fix | List reviews for a product with continuation-token paging |
| `leases` | `/id` | Required by the change feed trigger | — |

**Order document example:**
```json
{
  "id": "0193f1c2-....",
  "customerId": "c-7f3a...",
  "type": "order",
  "status": "Shipped",
  "orderDate": "2026-11-15T13:02:11Z",
  "shippedDate": "2026-11-16T08:40:00Z",
  "shippingAddress": { "street": "...", "city": "Haarlem", "postalCode": "2011AB", "country": "NL" },
  "lines": [ { "productId": "...", "productName": "Widget Pro", "unitPrice": 19.95, "quantity": 2 } ],
  "total": 39.90,
  "_etag": "..."
}
```
Lines are **embedded** (always read together with the order and bounded in size), and product name and price are **snapshotted** (denormalisation is correct here).

**Review document:** `{ id, productId, rating (1-5), title, body, createdUtc, alias }`. **No userId, email or IP address** (anonymity). `alias` is a free-text nickname or "Anonymous". For future marketing analytics, mention Cosmos analytical store / Microsoft Fabric mirroring or a change-feed export in the docs (not built).

**Indexing policy (`orders`):** include `/customerId/?`, `/orderDate/?`, `/status/?`; **exclude `/lines/*` and `/shippingAddress/*`**. This cuts the RU cost of each write. Do the same thinking for `reviews` (exclude `/body/?`). Note: the local emulator ignores custom indexing policies, so this has to be verified on Azure.

**RU measurement (required for a top grade):** log `response.RequestCharge` for every Cosmos call (structured logging). After deploying, run the `.http` scenario and record a table in the docs: *operation → measured RU → calls per order → RU per order*. Then calculate: "at X orders/second at peak we need Y RU/s, therefore autoscale max = Z". **Measure this on real Azure: the emulator does not report RUs.**

### 4.5 Azure Queue Storage (CQRS write side)
- Queues: `orders-place`, `orders-ship` (+ automatic `-poison` queues).
- Messages are small JSON DTOs (`PlaceOrderMessage`, `ShipOrderMessage`) with a `messageVersion` field.
- Docs: at-least-once delivery → idempotent handlers; `maxDequeueCount = 5`; `batchSize` / `newBatchThreshold` in `host.json` as the throttle for load leveling; scale out with more Function instances; per-queue and per-account throughput targets (look up the current numbers in the Microsoft docs and cite them).

---

## 5. CQRS and mediator

- **MediatR 12.5.0** (pin this version: it's the last one under the Apache 2.0 license; v13+ needs a license key). Define:
  ```csharp
  public interface ICommand<out TResponse> : IRequest<TResponse> { }
  public interface IQuery<out TResponse>   : IRequest<TResponse> { }
  ```
- Folder structure in Application: `Orders/Commands/PlaceOrder/{PlaceOrderCommand.cs, PlaceOrderHandler.cs, PlaceOrderValidator.cs}`, `Orders/Queries/GetOrder/...`, and so on.
- **Rules:**
  - Commands change state and return only an id or acknowledgement (`Guid`, `Unit`, or `AcceptedResult(orderId)`).
  - Queries never change state, use **read repositories** (`IOrderReadRepository`, `IProductReadRepository`), and return DTOs.
  - Commands use **write repositories** (`IOrderWriteRepository`, `IProductWriteRepository`) or **queue ports** (`IOrderCommandQueue`).
  - `ValidationBehavior<TRequest,TResponse>` (MediatR pipeline) runs every FluentValidation validator → `ValidationException` → the API maps it to **400 ProblemDetails**.
  - Optional `LoggingBehavior` that logs request name and duration.

### Commands
| Command | Endpoint / trigger | Store |
|---|---|---|
| `PlaceOrderCommand` | `POST /api/orders` | → queue `orders-place` |
| `PersistOrderCommand` | Function `ProcessPlaceOrder` | Cosmos `orders` |
| `ShipOrderCommand` | `POST /api/customers/{cid}/orders/{oid}/ship` | → queue `orders-ship` |
| `MarkOrderShippedCommand` | Function `ProcessShipOrder` | Cosmos `orders` |
| `ProjectOrderProcessingCommand` | Function `ProjectOrderProcessing` | Cosmos `order-processing` |
| `CreateProductCommand` / `UpdateProductCommand` | `POST/PUT /api/products` | SQL |
| `UploadProductImageCommand` | `POST /api/products/{id}/images` | Blob + SQL |
| `PostReviewCommand` | `POST /api/products/{id}/reviews` | Cosmos `reviews` |
| `RegisterUserCommand` | `POST /api/users` | Table |

### Queries
| Query | Endpoint | Store |
|---|---|---|
| `ListProductsQuery` | `GET /api/products?categoryId=&page=&pageSize=` | SQL |
| `GetProductQuery` | `GET /api/products/{id}` (includes image SAS URLs) | SQL + Blob |
| `GetProductReviewsQuery` | `GET /api/products/{id}/reviews?continuationToken=` | Cosmos `reviews` |
| `GetCustomerOrdersQuery` | `GET /api/customers/{cid}/orders` | Cosmos `orders` |
| `GetOrderQuery` | `GET /api/customers/{cid}/orders/{oid}` | Cosmos `orders` (point read) |
| `GetOrderProcessingMetricsQuery` | `GET /api/metrics/order-processing?from=&to=` | Cosmos `order-processing` |
| `GetUserQuery` | `GET /api/users/{id}` | Table |

### Business rules (Domain, unit tested)
- An order has 1 to 20 lines; quantity is 1 to 100; the total is computed from lines and can't be negative.
- `Order.MarkShipped(DateTimeOffset at)`: only allowed when `Status == Placed`; `at >= OrderDate`; otherwise throw `DomainException`. Shipping twice is an error, but **replaying the same message** is detected and ignored (idempotency).
- `Order.ProcessingTime => ShippedDate - OrderDate` (null until shipped).
- A review's rating is 1 to 5; body is at most 2000 characters; the review text must not contain an e-mail address (simple regex, to protect anonymity).
- Product price > 0; an inactive product can't be ordered.

---

## 6. Solution structure

```
WidgetCo.sln
src/
  WidgetCo.Domain/            # entities, value objects, domain rules. No package dependencies.
  WidgetCo.Application/       # business tier: commands, queries, handlers, validators, behaviors,
                              #   ports (interfaces), DTOs, queue message contracts
  WidgetCo.Infrastructure/    # data tier: EF Core (SQL), Cosmos, Blob, Table, Queue adapters,
                              #   DependencyInjection.cs (AddInfrastructure)
  WidgetCo.Api/               # controllers (thin: map HTTP -> mediator), ProblemDetails, OpenAPI
  WidgetCo.Functions/         # isolated worker: ProcessPlaceOrder, ProcessShipOrder, ProjectOrderProcessing
tests/
  WidgetCo.Domain.Tests/
  WidgetCo.Application.Tests/ # handlers + validators with NSubstitute fakes
  WidgetCo.Api.Tests/         # WebApplicationFactory with stubbed ports
  WidgetCo.Functions.Tests/   # functions call IMediator with the right command (mock IMediator)
infra/
  main.bicep                  # (+ modules) all Azure resources
docs/
  ARCHITECTURE.md             # diagram, tiers, CQRS flows (sequence diagrams), rubric mapping
  DATA-DESIGN.md              # section 4 in full, with RU measurements
  adr/                        # short Architecture Decision Records (1 page each)
docker-compose.yml            # Azurite + SQL Server + Cosmos emulator
requests.http                 # full demo scenario, in order
README.md                     # how to run locally, test, deploy
```

**Dependency rule:** Domain ← Application ← Infrastructure. Api and Functions reference Application + Infrastructure (composition roots). **Application never references Infrastructure.** Api and Functions never reference each other; they only share message contracts from Application.

Controllers contain **no logic**: build the command or query, `await mediator.Send(...)`, map the result to HTTP.

---

## 7. Local development

`docker-compose.yml`:
- **Azurite** `mcr.microsoft.com/azure-storage/azurite` (blob 10000, queue 10001, table 10002)
- **SQL Server** `mcr.microsoft.com/mssql/server:2022-latest` (1433, strong SA password from `.env`, which is git-ignored)
- **Cosmos DB emulator (Linux, vNext)** `mcr.microsoft.com/cosmosdb/linux/azure-cosmos-emulator:vnext-latest` started with `--protocol https` (the .NET SDK doesn't support HTTP mode). Ports 8081 and 1234 (Data Explorer). Use **gateway mode** in `CosmosClientOptions`. The certificate must be trusted locally, or for local dev only, use `ServerCertificateCustomValidationCallback` behind an `IsDevelopment()` check.
  - If the emulator is too much hassle, use the **real Azure Cosmos free-tier account for development** instead. RU numbers have to come from Azure anyway.

Configuration uses the Options pattern (`CosmosOptions`, `StorageOptions`, `SqlOptions`) and `appsettings.Development.json` with **emulator values only**. Real values go in user-secrets / app settings.

---

## 8. Packages (ask before adding others)

- **Api/Application:** `MediatR` **12.5.0**, `FluentValidation`, `FluentValidation.DependencyInjectionExtensions`, `Microsoft.AspNetCore.OpenApi` (+ `Scalar.AspNetCore` or Swagger UI for the demo)
- **Infrastructure:** `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.Azure.Cosmos`, `Azure.Storage.Blobs`, `Azure.Storage.Queues`, `Azure.Data.Tables`, `Azure.Identity`
- **Functions:** `Microsoft.Azure.Functions.Worker`, `Microsoft.Azure.Functions.Worker.Sdk`, `Microsoft.Azure.Functions.Worker.Extensions.Storage.Queues`, `Microsoft.Azure.Functions.Worker.Extensions.CosmosDB`, `Microsoft.Azure.Functions.Worker.ApplicationInsights`
- **Tests:** `xunit` (v3 or v2), `NSubstitute`, `Shouldly` (**not FluentAssertions v8+, which is commercial**), `Microsoft.AspNetCore.Mvc.Testing`, `coverlet.collector`

---

## 9. Milestones (do them in order and stop after each one for review)

**M0: Scaffolding.** Solution, projects, references following the dependency rule, `Directory.Build.props`, `.gitignore` (includes `local.settings.json`, `.env`), `docker-compose.yml`, empty README. `dotnet build` and `dotnet test` pass.

**M1: Domain + Application (no Azure yet).** Entities and rules; commands, queries, handlers, validators, `ValidationBehavior`; port interfaces; **unit tests for every handler, validator and domain rule** (aim for 30+ meaningful tests). Everything runs against NSubstitute fakes.

**M2: Infrastructure + API.** EF Core DbContext, configuration, migration and seed; Cosmos repositories (create containers and indexing policy at startup in Development via an `IHostedService` or a separate init step); Blob, Table and Queue adapters; RU logging; controllers; ProblemDetails; OpenAPI; `requests.http` covering the whole flow. API tests with `WebApplicationFactory` and stubbed ports.

**M3: Azure Functions.** `ProcessPlaceOrder`, `ProcessShipOrder` (QueueTrigger) and `ProjectOrderProcessing` (CosmosDBTrigger with `leases`). Functions are **thin**: deserialize → `mediator.Send(...)`. `host.json` with queue settings and comments. Function tests that mock `IMediator`. Run end to end locally.

**M4: Azure deployment.** `infra/main.bicep`: Storage account (blob, queue, table), Cosmos account (free tier) with database and containers (partition keys and indexing policy declared **in Bicep**, which documents the design), SQL server and free-offer database, Function App (Flex Consumption), App Service (Linux) for the API, Application Insights. Use **managed identity** + RBAC for Storage where feasible; SQL and Cosmos connection settings in app settings (never in git). Give the student exact `az` commands to deploy and to **delete the resource group** afterwards. Then run `requests.http` against Azure and **collect the RU measurements**.

**M5: Documentation and demo.** `docs/ARCHITECTURE.md` (diagram, tiers, CQRS sequence diagrams, rubric mapping table), `docs/DATA-DESIGN.md` (section 4 with measured RUs and the peak-load calculation), 4 to 6 ADRs (e.g. "Cosmos for orders", "Partition key /customerId", "Queue-based load leveling", "Table Storage for shared users", "MediatR for CQRS"), README with run, test and deploy steps, and a 5-minute demo script.

---

## 10. Definition of done (checklist before hand-in)

- [ ] `dotnet build` with zero warnings; `dotnet test` all green
- [ ] At least 2 (we have 3) Azure Functions in the isolated worker model, deployed and working in Azure
- [ ] Placing an order returns `202` within milliseconds; the order appears after the Function processes the queue
- [ ] Shipping an order updates `shippedDate`; the metrics endpoint shows the processing time
- [ ] Commands and queries are visibly separated (folders, marker interfaces, read/write repositories)
- [ ] No Azure SDK types in Domain/Application; every port has an interface and a test double
- [ ] No secrets in git history (check with `git log -p | grep -i "AccountKey\|Password"`)
- [ ] `DATA-DESIGN.md` explains every store, key, throughput choice and trade-off, **with measured RU numbers**
- [ ] The student can explain every partition key, why the queue exists, and why each store was chosen
- [ ] Azure resources stopped or deleted after grading (budget alert set)
---

## 11. Corrections and decisions made during implementation (these override the sections above)

Keep this list up to date. Each entry is something the student must be able to explain.

| # | Topic | Brief said | What we do instead, and why |
|---|---|---|---|
| C1 | Editor | Visual Studio 2026 | **VS Code** is used. "Multiple startup projects" is replaced by `.vscode/tasks.json` / `launch.json` (API + Functions host). Solution file is `WidgetCo.slnx` (new XML solution format, supported by .NET 10 SDK). |
| C2 | SDK | — | `global.json` pins the **.NET 10 SDK** (`10.0.100`, `latestFeature`). The machine also has .NET 11 installed; without the pin the build would use SDK 11. |
| C3 | Package versions | "latest" | NuGet now has **11.0.x** versions of EF Core / Mvc.Testing that target .NET 11. Always pin Microsoft.* runtime packages to **10.0.x**. |
| C4 | Functions telemetry | `Microsoft.Azure.Functions.Worker.ApplicationInsights` | The VS 2026 template uses **OpenTelemetry + Azure Monitor exporter** (`Microsoft.Azure.Functions.Worker.OpenTelemetry`), which is Microsoft's current recommendation. Kept; `host.json` has `"telemetryMode": "OpenTelemetry"`. |
| C5 | Functions host | — | Worker SDK **2.x** with `FunctionsApplication.CreateBuilder(args)` (the .NET 10 isolated template). Project was accidentally created as `net48`; fixed to `net10.0`. |
| C6 | Architecture diagram | `MED -- PlaceOrder / ShipOrder --> Q1` | `PlaceOrder` → `orders-place`; `ShipOrder` → `orders-ship` only. |
| C7 | Secrets | — | `local.settings.json` and `.env` are git-ignored; `local.settings.example.json` and `.env.example` are committed as templates. |
| C8 | Azure subscription | — | **Azure for Students.** A policy only allows these regions: `norwayeast`, `polandcentral`, `germanywestcentral`, `italynorth`, `austriaeast`. Bicep must use one of them. **Zero-cost rule:** only free tiers (Cosmos free tier, SQL free offer, Flex Consumption free grant, App Service **F1**), and delete the resource group after measuring. |
| C9 | Git | — | Commits are authored by the student only (no AI co-author trailers). |
| C10 | Timestamps | Function calls `order.MarkShipped(utcNow)` | `orderDate` and `shippedDate` are stamped by the **API at request time** and travel in the queue message. Otherwise a queue backlog at peak hours would inflate the "order processed" metric (we would measure our own queue, not the warehouse). It also makes replays detectable: same timestamp = replay (ignored), other timestamp = real second shipment (rejected). |
| C11 | Id generation (`Application/Common/Ids.cs`) | `Guid.CreateVersion7()` everywhere | Cosmos **hashes** partition keys, so orders/reviews use time-ordered v7. Table and Blob Storage partition by key **range**, so time-ordered keys would cause the "append-only" hot partition; user ids and product/image ids are random **v4**. Guarded by an architecture test. |
| C12 | `LoggingBehavior` | optional | **Not built.** ASP.NET Core and the Functions host already log request durations; RU logging lives in Infrastructure. Keeps Application free of extra packages. |
| C13 | Error mapping | ValidationException → 400 | `ValidationException` → 400, `NotFoundException` → 404, `ConflictException` / `ConcurrencyException` → 409, `DomainException` → **422** (business rule violated). |
| C14 | ShipOrder | enqueue directly | API does a 1 RU point read first, so the caller gets an immediate 404 (unknown / not yet persisted) or 409 (already shipped) instead of a message that can never succeed. |
| C15 | MarkOrderShipped failures | — | Not found / ETag conflict → **throw** (message retried, poison after 5). Business-rule violation → `Rejected` outcome, message completed (retrying cannot help). |
| C16 | Image ports | one `IProductImageStore` | Split into `IProductImageStore` (write: upload/delete) and `IProductImageUrlSigner` (read: SAS URL), so query handlers only depend on read ports (guarded by an architecture test). SAS creation is async because user-delegation SAS (managed identity) needs a call to Azure. |
| C17 | Upload consistency | — | Blob + SQL without a distributed transaction: domain rules checked before upload, **compensating delete** of the blob if the SQL save fails. |
| C18 | Indexing policy | exclude `/lines/*`, `/shippingAddress/*` | **Opt-in indexing**: exclude `/*` and include only the paths we filter/sort on (orders: customerId, orderDate, status; order-processing: processingMinutes; reviews: productId, createdUtc, rating). Cheaper writes, and new fields are not indexed by accident. Defined in `Infrastructure/Cosmos/CosmosContainers.cs` (and in Bicep in M4). |
| C19 | RU logging | log per call | A Cosmos `RequestHandler` (`RequestChargeLoggingHandler`) logs the RU charge of **every** call centrally as structured fields, so no repository can forget it. |
| C20 | Continuation tokens | raw | Returned **Base64Url-encoded** (opaque and URL-safe); invalid tokens give 400. **Emulator limitation:** the vNext emulator ignores `MaxItemCount` and returns everything with no token, so paging must be verified on Azure (M4). |
| C21 | Catalog caching | IMemoryCache | `CachedProductReadRepository` decorator: product lists cached 30 s, positive "exists" checks 5 min. Details are not cached (they contain the concurrency version + freshly signed SAS URLs). Redis in production. |
| C22 | Auth to stores | — | Locally: connection strings (emulators). In Azure: **managed identity** (`DefaultAzureCredential`) for Cosmos, Blob, Queue and Table, so there are no keys in config; image links then use a **user-delegation SAS**. |
| C23 | Local secrets | user-secrets | `scripts/set-dev-secrets.ps1` writes the SQL + Cosmos emulator connection strings to user-secrets. The script contains Microsoft's **public, well-known emulator key**; it is the only hit of the "AccountKey" git grep and is not a secret. |
| C24 | Store creation | IHostedService | `StoreInitializer` runs only in **Development** (API startup): SQL migration + seed, Cosmos db/containers, blob container, queues, table. In Azure, Bicep creates everything (the app needs no "create" permissions). |
| C25 | EF tooling | — | `dotnet-ef` is a **local tool** (`dotnet-tools.json`, run `dotnet tool restore`); `DesignTimeDbContextFactory` lets migrations be created without a database. |
| C26 | Functions input | bind to POCO | Queue triggers bind to `string` and deserialize explicitly with `JsonDefaults` (the same options the API writes with). A contract test in `WidgetCo.Functions.Tests` proves API output = Function input. The worker serializer is set to the same options for change-feed documents. |
| C27 | App settings | `Cosmos:ConnectionString` | Functions use double underscores (`Cosmos__ConnectionString`): ':' is not allowed in app setting names on Linux. Trigger connections: `AzureWebJobsStorage` (queues) and `CosmosDb` (change feed); identity-based in Azure (`__accountName` / `__accountEndpoint`). |
| C28 | Emulator TLS | `ServerCertificateCustomValidationCallback` behind IsDevelopment | **No certificate bypass in code at all.** The Functions host (change-feed trigger) validates TLS and cannot be told to skip it. The emulator's own cert is a leaf signed by a CA that ships in a public image, so trusting it is unsafe. Instead `scripts/setup-dev-cert.ps1` exports the already-trusted ASP.NET dev cert and the emulator serves it (`--cert-path`). Option renamed to `Cosmos:UseEmulator` (gateway mode only). |
| C29 | Change-feed trigger | — | `CreateLeaseContainerIfNotExists = false` (Bicep / initializer create `leases`; Cosmos data-plane RBAC cannot create containers anyway), `StartFromBeginning = true`, `MaxItemsPerInvocation = 100`, default 5 s poll (each poll costs RUs). Locally the host uses gateway mode via `AzureFunctionsJobHost__extensions__cosmosDB__connectionMode`; in Azure the default (direct). |
| C30 | Local peak test | — | 50 concurrent `POST /api/orders` on the emulators: 50 x 202, p50 74 ms / p95 240 ms; queue drained by the Functions in about 3 s, 0 failures. |
| C31 | Region | germanywestcentral | **Italy North.** Azure for Students has 0 App Service quota (F1 *and* B1) in germanywestcentral and polandcentral; italynorth/austriaeast/norwayeast pass preflight. Everything (data + compute) lives in ONE region. |
| C32 | Zero-cost guards | — | Cosmos `enableFreeTier` + `capacity.totalThroughputLimit: 1000` (hard cap), SQL `useFreeLimit` + `freeLimitExhaustionBehavior: AutoPause`, App Service **F1**, Flex with no always-ready instances, Log Analytics `dailyQuotaGb: 0.1`. Verified on the live resources after deployment. |
| C33 | No secrets anywhere | app settings with keys | Cosmos `disableLocalAuth`, Storage `allowSharedKeyAccess: false`, SQL **Entra-only** auth. API/Functions use system-assigned managed identities; least-privilege roles in `infra/modules/roles.bicep` (the API can only SEND queue messages; the other department can be given READ on the `Users` table only). The SQL DB user for the API identity is created by `scripts/setup-azure-sql.ps1` (db_datareader + db_datawriter, no DDL). |
| C34 | API telemetry | — | Added `Azure.Monitor.OpenTelemetry.AspNetCore` (approved by the student) so API logs/requests (incl. RU log lines) reach Application Insights like the Functions do. |
| C35 | Deploy tooling | `az functionapp ... config-zip` | Functions are published with **Core Tools** (`func azure functionapp publish`); the API zip is built with `tar` (PS 5.1 `Compress-Archive` writes backslash paths that Linux cannot unpack). Steps in `docs/DEPLOY.md`. |
| C36 | Measurements | — | Real RU + latency numbers in `docs/MEASUREMENTS.md` (create 6.67, point read 1, replace 10.67, upsert 5.90; `POST /api/orders` p50 16.8 ms server side). Finding: change-feed lease bookkeeping was ~45% of all RUs in the test window. |
| C37 | Documentation | — | `docs/ARCHITECTURE.md` (diagrams, CQRS sequences, rubric mapping), `docs/DATA-DESIGN.md` (per store + peak-load calculation from measured RUs, limits cited from Microsoft Learn), 6 ADRs, `docs/DEMO.md`. `set-dev-secrets.ps1` now also generates the Functions `local.settings.json`. |
