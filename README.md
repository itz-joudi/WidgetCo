# WidgetCo Online Store: Cloud Databases PoC

Proof of concept for moving the WidgetCo web shop to Azure (Cloud Databases, Assignment I), with the focus on the
**cloud database architecture**. A C# Web API (.NET 10) and three Azure Functions (isolated worker) on a polyglot
data tier: **Azure SQL** (catalog), **Blob Storage** (images), **Table Storage** (shared users),
**Queue Storage** (CQRS write path) and **Cosmos DB** (orders, metric read model, reviews). No frontend.

| Document | Contents |
|---|---|
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | diagrams, N-tier structure, CQRS flows (sequence diagrams), Functions, testing, security, **rubric mapping** |
| [docs/DATA-DESIGN.md](docs/DATA-DESIGN.md) | every store: why, access patterns, partition/row keys, indexing, throughput, scaling and sharding, **peak-load calculation** |
| [docs/MEASUREMENTS.md](docs/MEASUREMENTS.md) | RU charges and latencies measured on Azure |
| [docs/adr/](docs/adr/) | six architecture decision records |
| [docs/DEPLOY.md](docs/DEPLOY.md) | deploy to Azure and delete again |
| [docs/DEMO.md](docs/DEMO.md) | 5-minute demo script |
| [requests.http](requests.http) | the complete demo scenario as HTTP requests |

## How it works in one picture

```mermaid
flowchart LR
    C([client]) --> API[Web API] --> Q[[Queue]] --> F[Functions] --> O[(Cosmos orders<br/>pk /customerId)]
    O -. change feed .-> F --> M[(Cosmos order-processing<br/>pk /shippedDay)]
    API --> SQL[(Azure SQL catalog)]
    API --> B[(Blob images)]
    API --> T[(Table users)]
    API --> R[(Cosmos reviews<br/>pk /productId)]
```

`POST /api/orders` validates, prices server-side and enqueues, answering `202 Accepted` in ~17 ms (measured on
Azure). The Functions store and ship orders at a pace Cosmos DB can sustain (queue-based load leveling), and the
change feed builds the read model for the "order processed" metric (`shippedDate − orderDate`).

## Repository layout

```
src/
  WidgetCo.Domain           business rules (no dependencies)
  WidgetCo.Application      commands, queries, validators, MediatR pipeline, ports, message contracts
  WidgetCo.Infrastructure   SQL (EF Core), Cosmos, Blob, Queue, Table adapters, RU logging
  WidgetCo.Api              thin controllers, ProblemDetails, OpenAPI
  WidgetCo.Functions        ProcessPlaceOrder, ProcessShipOrder, ProjectOrderProcessing
tests/                      147 tests (Domain, Application, Api, Functions)
infra/                      Bicep: all Azure resources, free tiers, managed identity, RBAC
scripts/                    local dev setup, Azure SQL setup
docker-compose.yml          Azurite, SQL Server, Cosmos DB emulator
```

## Prerequisites

.NET 10 SDK (pinned in `global.json`) · Docker Desktop (Linux containers) · Azure Functions Core Tools v4 ·
Azure CLI (for deployment) · VS Code with the recommended extensions (C# Dev Kit, Azure Functions, REST Client).

## Run locally

```powershell
copy .env.example .env                                           # then set a strong SA_PASSWORD
dotnet dev-certs https --trust                                   # once per machine
./scripts/setup-dev-cert.ps1                                     # Cosmos emulator serves the trusted dev cert
docker compose up -d                                             # Azurite, SQL Server, Cosmos emulator
dotnet tool restore                                              # dotnet-ef (local tool)
./scripts/set-dev-secrets.ps1                                    # user-secrets + Functions local.settings.json
dotnet build
```

Start everything with the VS Code task **"run all (API + Functions)"** (or debug configuration
**"API + Functions"**). On its first start in Development the API applies the SQL migration with seed data and
creates all Cosmos containers, queues, the blob container and the table in the emulators.
Then open http://localhost:5276/scalar or run [requests.http](requests.http) top to bottom.

## Test

```powershell
dotnet test      # 147 tests, no database or Azure account needed
```

## Deploy to Azure

See [docs/DEPLOY.md](docs/DEPLOY.md): one Bicep deployment, one SQL setup script, two publish commands, and
`az group delete -n rg-widgetco-poc --yes` to remove everything. All resources use free tiers.
