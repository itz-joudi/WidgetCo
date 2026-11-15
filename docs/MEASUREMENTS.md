# Measurements on Azure (raw data)

Measured on **15 Nov 2026, ~19:30–19:45 UTC**, deployment in **Italy North**: Cosmos DB free tier (1000 RU/s shared),
API on App Service F1, Functions on Flex Consumption, Azure SQL free offer. Workload: 1 user, 21 orders placed,
21 orders shipped (+1 rejected second shipment), 5 reviews, review paging, metrics queries, 1 image upload.
Source: the `RequestChargeLoggingHandler` log lines (every Cosmos call made by our code) in Application Insights,
plus the Cosmos account metric `TotalRequestUnits` (includes the change-feed trigger's own calls).

## 1. RU charge per operation (our code, Application Insights)

| Host | Container | Operation | What it is | Calls | RU (avg) |
|---|---|---|---|---|---|
| Functions | orders | POST (create) | `ProcessPlaceOrder` stores an order (2 lines) | 21 | **6.67** |
| Functions | orders | GET item | `ProcessShipOrder` point read before update | 21 | **1.00** |
| Functions | orders | PUT item | `ProcessShipOrder` replace with ETag (`If-Match`) | 21 | **10.67** |
| Functions | order-processing | POST (upsert) | change-feed projection writes one read-model doc | 21 | **5.90** |
| API | orders | GET item | point read (`GET order`, ship pre-check) | 21* | **1.00** |
| API | orders | QUERY | "my orders", single partition, ORDER BY orderDate | 1* | **3.29** |
| API | order-processing | QUERY | daily aggregate (COUNT/AVG/MIN/MAX) in one partition | 2* | **2.27–2.57** |
| API | reviews | POST (create) | anonymous review | 4* | **6.67** |
| API | reviews | QUERY | reviews per product, page of 2, ORDER BY createdUtc | 2* | **2.85–2.95** |
| API | any | POST container -> 200 | query-plan fetch by the SDK | – | 0 |

\* API counts are lower than the real number of calls because Application Insights samples API telemetry
(rate-limited sampling); RU charges are deterministic, so the averages are exact. Function counts are complete.

## 2. Whole account, by container and operation (Azure Monitor metric, same 3 h window)

| Container | Operation | RU |
|---|---|---|
| orders | Replace | 224.0 (= 21 x 10.67) |
| orders | Create | 140.0 (= 21 x 6.67) |
| orders | ReadFeed (change feed) | 91.0 |
| orders | Read | 85.0 |
| order-processing | Upsert | 124.0 (= 21 x 5.90) |
| reviews | Create | 33.3 (= 5 x 6.67) |
| **leases** | Query + Replace + Read | **445.0** (245.4 + 150.6 + 49.0) |
| (metadata) | Other | 60.8 |
| **Total** | | **1203.0** |

Finding: the change-feed trigger's bookkeeping (`leases`) plus `ReadFeed` cost **536 RU, ~45% of all RUs**
in this window. That cost is mostly time-based (polling every 5 s, lease renewals) rather than per order, so
at real order volumes its share drops, but it is a fixed background cost to budget for.

## 3. Latency (server side, Application Insights `AppRequests`)

| Request / Function | n | p50 | p95 |
|---|---|---|---|
| `POST api/orders` (validate + SQL prices + Table customer + enqueue) | 18 | **16.8 ms** | 841 ms (first call, cold) |
| `POST .../ship` (1 RU point read + enqueue) | 13 | **16.2 ms** | 58.8 ms |
| `ProcessPlaceOrder` (Function) | 21 | **23.5 ms** | 1158 ms (cold start) |
| `ProcessShipOrder` (Function) | 21 | 1162 ms host-side, **13.7 ms** in our code | burst: 20 messages arrived as one batch and waited in the host |
| `ProjectOrderProcessing` (change feed batches) | 5 | 318 ms | 880 ms |

Client side (from the Netherlands to Italy North, 20 sequential orders, warm): p50 144 ms, p95 189 ms, all `202 Accepted`.

## 4. Other checks on Azure

- Continuation-token paging works on real Cosmos (page 1: 2 items + token, page 2: 2 items + token). The local
  emulator ignores `MaxItemCount` (it returns every item without a token), so paging can only be verified on Azure.
- Image links are **user-delegation SAS** (`skoid=` in the URL, signed through Entra ID, no account key exists);
  download with SAS 200, without SAS refused.
- Second shipment of the same order: 409. Metrics endpoint: 21 orders, avg 0.39 min (shipped right after placing).

## 5. Derived numbers (input for the peak-load calculation in DATA-DESIGN.md)

| Per order | RU |
|---|---|
| At PLACE time (the peak-hour bottleneck): create | **6.67** |
| At SHIP time: API pre-check 1 + Function read 1 + replace 10.67 | **12.67** |
| Read model: upsert | **5.90** |
| **Full lifecycle** (excluding fixed change-feed overhead) | **25.24** |

With the free-tier 1000 RU/s, the Functions can store at most about 1000 / 6.67 = **~150 orders per second**
(if nothing else runs). Anything above that waits in the queue instead of failing (load leveling), and the
Cosmos SDK retries 429 responses automatically.

## Queries used

```kusto
// RU per operation (workspace-based App Insights -> table AppTraces)
AppTraces
| where Properties.CategoryName == "WidgetCo.Infrastructure.Cosmos.RequestChargeLoggingHandler"
| extend op = tostring(Properties.Operation), res = tostring(Properties.Resource),
         status = toint(Properties.StatusCode), ru = todouble(Properties.RequestCharge)
| extend container = extract("colls/([^/]+)", 1, res), target = iff(res has "/docs/", "item", "container")
| summarize calls = count(), avgRU = round(avg(ru), 2) by host = AppRoleName, container, op, target, status

// Latency per endpoint / function
AppRequests
| summarize n = count(), p50 = percentile(DurationMs, 50), p95 = percentile(DurationMs, 95) by AppRoleName, Name
```

```powershell
# Whole-account RU by container and operation (Azure Monitor metric)
az monitor metrics list --resource <cosmos-account-resource-id> --metric TotalRequestUnits `
  --aggregation Total --interval PT1H --offset 3h --dimension CollectionName OperationType
```
