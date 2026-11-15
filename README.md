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
| [docs/DECISIONS.md](docs/DECISIONS.md) | smaller implementation decisions and problems solved along the way |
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

## Prerequisites (Windows)

| Tool | Version | Check |
|---|---|---|
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | 10.0.100 or newer 10.0.x (pinned in `global.json`) | `dotnet --list-sdks` |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | running, **Linux containers** | `docker info` |
| [Azure Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local) | v4 | `func --version` |
| Azure CLI | only needed to deploy | `az --version` |
| VS Code (optional) | with the recommended extensions: C# Dev Kit, Azure Functions, REST Client | |

Clone the repository to a **short path** such as `C:\src\WidgetCo`: the Functions build creates deeply nested
folders, and Windows' 260-character path limit then breaks the build (`MSB3030: Could not copy the file`).

The setup scripts are PowerShell. If Windows refuses to run them ("running scripts is disabled on this system"),
allow local scripts once for your user: `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`.

## Run locally

Run these from the repository root in PowerShell. The first `docker compose up` downloads about 3 GB of images.

```powershell
# 1. Local passwords file (git-ignored). Edit .env and choose a strong SA_PASSWORD
#    (8+ characters with upper case, lower case, a digit and a symbol).
copy .env.example .env

# 2. HTTPS certificate for localhost (once per machine; Windows asks you to confirm).
dotnet dev-certs https --trust

# 3. Let the Cosmos DB emulator use that trusted certificate (writes .certs/ and COSMOS_CERT_PASSWORD in .env).
./scripts/setup-dev-cert.ps1

# 4. Start the emulators: Azurite (Blob/Queue/Table), SQL Server, Cosmos DB. Wait ~30 s until they are ready.
docker compose up -d

# 5. Local connection strings -> dotnet user-secrets, and generate the Functions' local.settings.json.
./scripts/set-dev-secrets.ps1

# 6. Build and test.
dotnet build
dotnet test      # 147 tests, no database or Azure account needed
```

**Start the API and the Functions.** Either in VS Code with **Terminal → Run Task → "run all (API + Functions)"**,
or in two terminals:

```powershell
dotnet run --project src/WidgetCo.Api --launch-profile http            # terminal 1: API on http://localhost:5276
cd src/WidgetCo.Functions; func start                                    # terminal 2: Functions host
```

On its first start the API creates everything in the emulators: the SQL database with 20 seed products, the Cosmos
database and containers, the queues, the blob container and the table (log line `Store initialization: ...`).
The Functions host lists three functions: `ProcessPlaceOrder`, `ProcessShipOrder` and `ProjectOrderProcessing`.

**Try it:** open http://localhost:5276/scalar (interactive API docs), or open [requests.http](requests.http) in VS Code
and click **Send Request** on each request from top to bottom: browse products, register a user, place an order
(`202 Accepted`), see it appear, ship it, and read the "order processed" metric.

| Local endpoint | |
|---|---|
| http://localhost:5276 | Web API (`/scalar` docs, `/health`) |
| http://localhost:1234 | Cosmos DB emulator Data Explorer |
| localhost:1433 | SQL Server (user `sa`, password from `.env`) |
| localhost:10000-10002 | Azurite Blob / Queue / Table |

## Troubleshooting

| Problem | Fix |
|---|---|
| `docker compose` says `SA_PASSWORD` or `COSMOS_CERT_PASSWORD` is not set | Steps 1 and 3 were skipped |
| Build error `MSB3030: Could not copy the file ... WorkerExtensions ...` | The repository path is too long; clone it to a short path like `C:\src\WidgetCo` |
| SQL Server container stops right after starting | The `SA_PASSWORD` in `.env` is too weak; change it, then `docker compose up -d` and run step 5 again |
| Port 10000 already in use | Another Azurite is running (e.g. from Visual Studio); stop it, or remove the `azurite` service from `docker-compose.yml` |
| API fails at startup with a connection error | The emulators are not ready yet (Cosmos needs ~30 s); start the API again |
| Functions log `UntrustedRoot` for `ProjectOrderProcessing` | Run step 2 and 3, then `docker compose up -d --force-recreate cosmos` |
| `GET` order returns 404 right after placing it | Expected for a moment: the order is still in the queue. Check that the Functions host is running |

## Deploy to Azure

See [docs/DEPLOY.md](docs/DEPLOY.md): one Bicep deployment, one SQL setup script, two publish commands, and
`az group delete -n rg-widgetco-poc --yes` to remove everything. All resources use free tiers.
