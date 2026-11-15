# 5-minute demo script

## Before the demo (10 minutes earlier)

1. Azure is deployed ([DEPLOY.md](DEPLOY.md)). **Warm it up**: App Service F1 and Flex Consumption go to sleep when
   idle, and the first call can take ~60 s.
   ```powershell
   $api = 'https://<apiUrl>'            # output "apiUrl" of the deployment
   Invoke-RestMethod "$api/health"; Invoke-RestMethod "$api/api/products?pageSize=1" | Out-Null
   ```
2. In [requests.http](../requests.http) set `@baseUrl = https://<apiUrl>`. Open these tabs:
   - `<apiUrl>/scalar` (API docs)
   - Azure portal → Cosmos DB account → **Data Explorer** (container `orders`, **Settings** = partition key + indexing policy)
   - Azure portal → Application Insights → **Logs** with the RU query from [MEASUREMENTS.md](MEASUREMENTS.md)
   - VS Code with [DATA-DESIGN.md](DATA-DESIGN.md) section 7 (peak-load calculation)
3. **Fallback** if Azure is not available: `docker compose up -d`, then VS Code task **"run all (API + Functions)"**
   and `@baseUrl = http://localhost:5276`. Everything works the same, except that the emulator reports no real RUs.

## Script

| Time | Show | Say (key points) |
|---|---|---|
| **0:00–0:45** | [ARCHITECTURE.md](ARCHITECTURE.md) overview diagram | Ordering is the bottleneck, so the API only validates and **queues**; Functions write to Cosmos at a sustainable rate. One store per kind of data (polyglot). Five projects, Domain ← Application ← Infrastructure. |
| **0:45–1:30** | requests.http **1–2** (catalog, product details) | Catalog in **Azure SQL**: covering index, paging, 30 s cache, rowversion. Image **bytes in Blob**, only metadata in SQL, and the response contains a **15-minute SAS link** (open it in the browser). |
| **1:30–2:30** | requests.http **6, 8, 9** (register user, place order, get order) | User in **Table Storage**: PartitionKey = userId, a point query, and a boundary that can be shared with the other department. Place order → **202 Accepted in milliseconds** + Location. Seconds later `GET` returns the order: `ProcessPlaceOrder` stored it. In Data Explorer: the document, its partition key `customerId`, embedded lines with price snapshot. |
| **2:30–3:20** | requests.http **11, 12, 13** (ship, ship again, metrics) | Ship → `orders-ship` queue → `ProcessShipOrder` updates with an **ETag**. Shipping again → **409**. The **change feed** updated the read model `order-processing` (pk `/shippedDay`); the metric is one cheap query per day. |
| **3:20–4:15** | App Insights RU query + DATA-DESIGN.md section 7 | **Measured RUs**: point read 1, create 6.67, replace 10.67, upsert 5.9. With these numbers: without the queue ~6,350 RU/s at a 500 orders/s burst, with the queue ~1,570 RU/s → autoscale max 2,000. Interesting finding: change-feed lease bookkeeping was ~45% of all RUs in the test window. |
| **4:15–4:45** | Terminal: `dotnet test` (147 green); [ArchitectureTests.cs](../tests/WidgetCo.Application.Tests/Architecture/ArchitectureTests.cs) | Every port has a fake: tests need no database. API tests run the real HTTP pipeline with stubbed ports. Architecture tests guard the rules: no Azure SDK in the business tier, every request is a command or a query, query handlers only use read ports. |
| **4:45–5:00** | [roles.bicep](../infra/modules/roles.bicep) | No secrets anywhere: managed identities, keys disabled, least privilege (the API can only *send* queue messages). Runs entirely on free tiers. |

## Likely questions (short answers)

- **Why `/customerId` and not `/id`?** Both spread writes, but with `/id` "my orders" becomes a query over every
  partition. With `/customerId` both access patterns are single-partition, and one customer never reaches 20 GB.
- **Isn't `/shippedDay` a hot partition?** Yes, deliberately: all writes of one day go to one partition. That is
  fine up to ~1,700 shipments/s; above that, a synthetic key `day-bucket`. In return the metric query is one
  partition per day.
- **What if the same queue message arrives twice?** Create with the same id → 409 → "already existed". Shipment
  replay with the same timestamp → ignored. Projection → upsert by order id.
- **Why stamp the dates in the API?** A queue backlog would otherwise make orders look slower to process than they were.
- **Why Table Storage for users?** Its own access boundary for the other department (table-scoped RBAC), cheap
  point lookups, and the shop only depends on `IUserDirectory`.
- **Why not Service Bus?** Queue Storage covers the load (2,000 msgs/s per queue) and is nearly free; Service Bus
  or partitioned queues are the next step.
- **What does it cost?** €0 on free tiers. Production: autoscale max 2,000 RU/s on `orders`, billing at 10% of
  that outside peak hours.
