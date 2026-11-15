# Architecture: WidgetCo online store PoC

A proof of concept for moving the WidgetCo web shop to Azure, with the focus on the cloud database architecture.
It consists of a **C# Web API** (.NET 10, ASP.NET Core) and **three Azure Functions** (isolated worker), no
frontend. The data design itself (stores, keys, throughput, measurements) is in [DATA-DESIGN.md](DATA-DESIGN.md);
the main decisions are in [adr/](adr/).

## 1. Overview

```mermaid
flowchart LR
    Client([HTTP client / requests.http]) --> API

    subgraph AppService["App Service (Linux)"]
      API["WidgetCo.Api<br/>controllers → IMediator"]
    end

    subgraph Flex["Functions (Flex Consumption)"]
      F1["ProcessPlaceOrder<br/>QueueTrigger"]
      F2["ProcessShipOrder<br/>QueueTrigger"]
      F3["ProjectOrderProcessing<br/>CosmosDBTrigger"]
    end

    API -- "PlaceOrder" --> Q1[["Queue: orders-place"]]
    API -- "ShipOrder" --> Q2[["Queue: orders-ship"]]
    API -- "catalog (EF Core)" --> SQL[("Azure SQL<br/>Products, Categories, ProductImages")]
    API -- "image bytes / SAS links" --> BLOB[("Blob<br/>product-images")]
    API -- "users" --> TABLE[("Table<br/>Users")]
    API -- "reviews" --> COSR[("Cosmos: reviews<br/>pk /productId")]
    API -- "read orders" --> COSO
    API -- "read metrics" --> COSM

    Q1 --> F1 --> COSO[("Cosmos: orders<br/>pk /customerId")]
    Q2 --> F2 --> COSO
    COSO -. "change feed" .-> F3 --> COSM[("Cosmos: order-processing<br/>pk /shippedDay")]
```

**The key idea:** placing orders is the scenario's bottleneck at peak hours. The API therefore does only the
cheap part synchronously (validate, look up prices, enqueue) and answers `202 Accepted`. The Functions do the
database writes at a pace the database can handle (**queue-based load leveling**), and a change-feed Function
keeps a **read model** for the "order processed" metric up to date. Reads and writes are separated end to end (CQRS).

## 2. N-tier structure

```mermaid
flowchart TB
    Api["WidgetCo.Api<br/>(presentation: HTTP)"] --> App
    Fn["WidgetCo.Functions<br/>(presentation: triggers)"] --> App
    Api --> Infra
    Fn --> Infra
    Infra["WidgetCo.Infrastructure<br/>(data tier: adapters)"] --> App
    App["WidgetCo.Application<br/>(business tier: commands, queries, validation, ports)"] --> Dom
    Dom["WidgetCo.Domain<br/>(business rules, no dependencies)"]
```

| Project | Tier | Contains | Depends on |
|---|---|---|---|
| [WidgetCo.Domain](../src/WidgetCo.Domain) | business rules | `Order`, `OrderLine`, `Product`, `Review`, `UserProfile`, `Address`; all invariants | nothing (no NuGet packages) |
| [WidgetCo.Application](../src/WidgetCo.Application) | business / service layer | commands, queries, handlers, FluentValidation validators, `ValidationBehavior`, **ports** (interfaces), DTOs, queue message contracts | Domain, MediatR, FluentValidation |
| [WidgetCo.Infrastructure](../src/WidgetCo.Infrastructure) | data tier | **adapters**: EF Core (SQL), Cosmos repositories, Blob/Queue/Table clients, RU logging, store initializer | Application + Azure SDKs |
| [WidgetCo.Api](../src/WidgetCo.Api) | presentation | thin controllers, ProblemDetails error mapping, OpenAPI/Scalar | Application, Infrastructure (composition root) |
| [WidgetCo.Functions](../src/WidgetCo.Functions) | presentation (event-driven) | 3 thin functions: deserialize, `mediator.Send`, log | Application, Infrastructure (composition root) |

**Dependency rule:** Domain ← Application ← Infrastructure. The Application layer never references Infrastructure
or any Azure SDK; Api and Functions never reference each other and only share the message contracts from
Application. This is enforced by **architecture tests**
([ArchitectureTests.cs](../tests/WidgetCo.Application.Tests/Architecture/ArchitectureTests.cs)).

**Where the rules live:**
- **Validation** (shape of the input, all errors at once → 400): FluentValidation validators, run for every
  request by the MediatR [ValidationBehavior](../src/WidgetCo.Application/Common/Behaviors/ValidationBehavior.cs).
- **Business rules** (invariants → 422): domain entities, e.g. an order has 1–20 lines and quantities 1–100,
  an inactive product cannot be ordered, an order cannot be shipped twice or before it was placed, a review cannot
  contain an e-mail address. The database enforces some of them again with check constraints (defence in depth).
- **Error mapping**: one [ApiExceptionHandler](../src/WidgetCo.Api/Errors/ApiExceptionHandler.cs) turns
  `ValidationException` → 400, `NotFoundException` → 404, `ConflictException`/`ConcurrencyException` → 409,
  `DomainException` → 422, anything else → 500 without internal details.

## 3. CQRS and the mediator

Every request is either an `ICommand<T>` or an `IQuery<T>` ([Cqrs.cs](../src/WidgetCo.Application/Abstractions/Messaging/Cqrs.cs)),
dispatched by **MediatR** (mediator pattern). They live in separate `Commands/` and `Queries/` folders per feature.

| | Commands (change state) | Queries (read only) |
|---|---|---|
| Return | only an id / acknowledgement | DTOs |
| Use | **write** repositories or the **queue** port | **read** repositories only |
| Orders | `PlaceOrder` (→ queue), `PersistOrder`, `ShipOrder` (→ queue), `MarkOrderShipped`, `ProjectOrderProcessing` | `GetOrder`, `GetCustomerOrders`, `GetOrderProcessingMetrics` |
| Catalog | `CreateProduct`, `UpdateProduct`, `UploadProductImage` | `ListProducts`, `GetProduct` |
| Reviews / users | `PostReview`, `RegisterUser` | `GetProductReviews`, `GetUser` |

Separation goes deeper than folders:
- **Separate read and write ports**: `IOrderWriteRepository` (domain objects + ETag) vs `IOrderReadRepository`
  (DTOs), `IProductWriteRepository` vs `IProductReadRepository`, `IProductImageStore` vs `IProductImageUrlSigner`.
  An architecture test fails if a query handler depends on a write port or a queue.
- **Separate write path through Azure Queue Storage**: order commands are messages; the Functions execute them.
- **Separate read model**: `order-processing` is built from the write model's change feed and optimised for the
  metric query (pre-computed values, partitioned by day).

### 3.1 Place an order

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant A as API (PlaceOrderHandler)
    participant T as Table: Users
    participant S as SQL: Products
    participant Q as Queue: orders-place
    participant F as ProcessPlaceOrder
    participant O as Cosmos: orders
    C->>A: POST /api/orders {customerId, items}
    A->>A: ValidationBehavior (FluentValidation)
    par lookups in parallel
        A->>T: point query (customer + address)
        A->>S: prices + names (no tracking)
    end
    A->>A: Order.Place(...) domain rules, orderDate = now
    A->>Q: PlaceOrderMessage (v1)
    A-->>C: 202 Accepted + Location (p50 16.8 ms server-side)
    Q->>F: message (at-least-once)
    F->>O: create item (pk = customerId), 6.67 RU
    Note over F,O: duplicate delivery → 409 → "already existed" (idempotent)
```

### 3.2 Ship an order and build the read model

```mermaid
sequenceDiagram
    autonumber
    participant W as Warehouse
    participant A as API (ShipOrderHandler)
    participant O as Cosmos: orders
    participant Q as Queue: orders-ship
    participant F2 as ProcessShipOrder
    participant F3 as ProjectOrderProcessing
    participant M as Cosmos: order-processing
    W->>A: POST /api/customers/{c}/orders/{o}/ship
    A->>O: point read (1 RU), 404 / 409 checks
    A->>Q: ShipOrderMessage (shippedDate = now)
    A-->>W: 202 Accepted
    Q->>F2: message
    F2->>O: point read (1 RU) + order.MarkShipped(shippedDate)
    F2->>O: replace with If-Match ETag (10.67 RU)
    O-->>F3: change feed (batch of changed orders)
    F3->>M: upsert {shippedDay, processingMinutes} (5.90 RU)
```

### 3.3 Read the "order processed" metric

```mermaid
sequenceDiagram
    participant C as Client
    participant A as API (GetOrderProcessingMetricsHandler)
    participant M as Cosmos: order-processing
    C->>A: GET /api/metrics/order-processing?from=...&to=...
    loop each day (parallel, max 31)
        A->>M: SELECT COUNT, AVG, MIN, MAX in partition "yyyy-MM-dd" (~2.5 RU)
    end
    A-->>C: per day + overall (weighted average)
```

## 4. Azure Functions

| Function | Trigger | Command | Failure behaviour |
|---|---|---|---|
| [ProcessPlaceOrder](../src/WidgetCo.Functions/Functions/ProcessPlaceOrder.cs) | Queue `orders-place` | `PersistOrderCommand` | duplicate = success; any error → retry, poison queue after 5 attempts |
| [ProcessShipOrder](../src/WidgetCo.Functions/Functions/ProcessShipOrder.cs) | Queue `orders-ship` | `MarkOrderShippedCommand` | replay = success; business-rule rejection = completed + warning; not found / ETag conflict → retry |
| [ProjectOrderProcessing](../src/WidgetCo.Functions/Functions/ProjectOrderProcessing.cs) | Cosmos change feed on `orders` (leases in `leases`) | `ProjectOrderProcessingCommand` | upsert by order id: replays are harmless |

The functions are deliberately **thin**: deserialize, `mediator.Send`, log. All logic is in the Application and
Domain layers, so the same handlers are unit-tested without the Functions runtime. Load-leveling settings and their
explanation are in [host.json](../src/WidgetCo.Functions/host.json).

## 5. Loose coupling and testability

- **Ports and adapters**: 12 port interfaces in [Application/Ports](../src/WidgetCo.Application/Ports), one adapter
  each in Infrastructure, wired only in [DependencyInjection.cs](../src/WidgetCo.Infrastructure/DependencyInjection.cs).
  Swapping a store (e.g. users → Entra ID) means one new adapter and no business-code change.
- **Independent services**: the API and the Functions are deployed, scaled and failing independently and only
  communicate through queue messages and the database. If the Functions are down, the API keeps accepting orders.
- **No hidden statics**: time comes from `TimeProvider`, ids from one `Ids` class, every I/O method is `async`
  with a `CancellationToken`.

| Test project | Tests | What is tested | Test doubles |
|---|---|---|---|
| WidgetCo.Domain.Tests | 47 | every business rule | none needed (pure code) |
| WidgetCo.Application.Tests | 70 | every handler and validator, the validation pipeline, architecture rules | NSubstitute fakes for all ports, fixed clock |
| WidgetCo.Api.Tests | 19 | real HTTP pipeline (routing, binding, status codes, ProblemDetails, Location headers) | `WebApplicationFactory` with every port stubbed |
| WidgetCo.Functions.Tests | 11 | each function sends the right command; failures propagate; API↔Function message contract | mocked `IMediator` |
| **Total** | **147** | | |

Run `dotnet test`: all green, no database or Azure account needed.

## 6. Security (no secrets anywhere)

- **Managed identities**: the API and the Functions each have a system-assigned identity. Cosmos DB has key auth
  disabled, the storage account has shared-key access disabled, and Azure SQL accepts Entra ID logins only. There
  is no connection string with a key or password in app settings, code or git.
- **Least privilege** ([roles.bicep](../infra/modules/roles.bicep)): the API can only *send* queue messages; only
  the Functions can read and delete them; the other department can be given read access to the `Users` table only.
  The API's SQL user can read and write data but not change the schema.
- **Data minimisation**: reviews store no personal data; orders store only `customerId` and an address snapshot.
- **Images**: private container, short-lived user-delegation SAS links.
- **Local development**: emulators only, passwords in `dotnet user-secrets` / git-ignored files; the Cosmos
  emulator serves the trusted ASP.NET dev certificate, so certificate validation is never switched off in code.

## 7. Deployment

All resources are defined in Bicep ([infra/main.bicep](../infra/main.bicep) + modules), including the Cosmos
partition keys and indexing policies, so the infrastructure code documents the data design. The PoC runs entirely
on free tiers (Cosmos DB free tier with a 1000 RU/s hard cap, Azure SQL free offer with auto-pause, App Service F1,
Flex Consumption free grant, Log Analytics daily cap). Steps: [DEPLOY.md](DEPLOY.md).

## 8. Rubric mapping

| Rubric item | Where to look |
|---|---|
| **Cloud database architecture (45)**: scalable data services, resource allocation, throughput (keys, shards) | [DATA-DESIGN.md](DATA-DESIGN.md): store per data type, partition/row key per container and table with rejected alternatives, indexing policies, shared vs dedicated autoscale throughput, **measured RU charges** ([MEASUREMENTS.md](MEASUREMENTS.md)), **peak-load calculation** (section 7), hot-partition analysis, scaling/sharding per store. Code: [cosmos.bicep](../infra/modules/cosmos.bicep), [CosmosContainers.cs](../src/WidgetCo.Infrastructure/Cosmos/CosmosContainers.cs), [CatalogConfigurations.cs](../src/WidgetCo.Infrastructure/Sql/Configurations/CatalogConfigurations.cs), [RequestChargeLoggingHandler.cs](../src/WidgetCo.Infrastructure/Cosmos/RequestChargeLoggingHandler.cs) |
| **N-tier (10)**: data tier, business tier (service layer, validation, business rules), ≥ 2 Functions | Section 2 (5 projects, dependency rule), validators + `ValidationBehavior`, domain rules, **3 Functions** (section 4) |
| **Loosely coupled (20)**: independent services, testable with mocks/stubs | Section 5: ports/adapters, API and Functions only coupled through queues, 147 tests with NSubstitute and `WebApplicationFactory`, architecture tests |
| **CQRS (25)**: separate reads and writes, mediator, Azure Queue integration | Section 3: `ICommand`/`IQuery` on MediatR, `Commands/` vs `Queries/`, separate read/write repositories, write path through **Azure Queue Storage**, read model built by the change feed |

Decisions: [ADR-001 polyglot persistence](adr/ADR-001-polyglot-persistence.md) ·
[ADR-002 Cosmos orders /customerId](adr/ADR-002-cosmos-orders-partition-key.md) ·
[ADR-003 queue-based load leveling](adr/ADR-003-queue-based-load-leveling.md) ·
[ADR-004 Table Storage for shared users](adr/ADR-004-table-storage-shared-users.md) ·
[ADR-005 CQRS with MediatR and a change-feed read model](adr/ADR-005-cqrs-mediatr-read-model.md) ·
[ADR-006 managed identity, no secrets](adr/ADR-006-managed-identity-no-secrets.md)
