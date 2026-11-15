# WidgetCo Online Store: Cloud Databases PoC

Proof of concept for the *Cloud Databases* course (Assignment I). A C# Web API plus 3 Azure Functions (isolated worker, .NET 10) with a polyglot cloud data tier: Azure SQL, Blob, Table, Queue Storage and Cosmos DB.

- Architecture: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) *(M5)*
- Data design, partition keys and RU measurements: [docs/DATA-DESIGN.md](docs/DATA-DESIGN.md) *(M5)*
- Project brief for AI assistants: [AGENTS.md](AGENTS.md)

## Prerequisites

- .NET 10 SDK (pinned in `global.json`)
- Docker Desktop (Linux containers)
- Azure Functions Core Tools v4 (`func`)
- Azure CLI (`az`) for deployment

## Run locally

```powershell
copy .env.example .env                                           # then set a strong SA_PASSWORD
copy src\WidgetCo.Functions\local.settings.example.json src\WidgetCo.Functions\local.settings.json
dotnet dev-certs https --trust                                   # once per machine
./scripts/setup-dev-cert.ps1                                     # Cosmos emulator serves the trusted dev cert
docker compose up -d                                             # Azurite, SQL Server, Cosmos emulator
dotnet tool restore                                              # dotnet-ef (local tool)
./scripts/set-dev-secrets.ps1                                    # local connection strings -> user-secrets
dotnet build
dotnet test
```

In VS Code: **Terminal → Run Task → "run all (API + Functions)"**, or the **"API + Functions"** debug configuration.

On its first start in Development the API applies the SQL migration (with seed data) and creates all Cosmos containers, queues, the blob container and the table in the emulators.

- Interactive API docs: http://localhost:5276/scalar
- Demo scenario: [requests.http](requests.http) (VS Code REST Client extension). Run the requests in order.

## Status

| Milestone | Status |
|---|---|
| M0 Scaffolding | ✅ |
| M1 Domain + Application + unit tests (117 tests) | ✅ |
| M2 Infrastructure + API (136 tests) | ✅ |
| M3 Azure Functions (147 tests, end-to-end verified locally) | ✅ |
| M4 Azure deployment + RU measurements (Italy North, see docs/MEASUREMENTS.md) | ✅ |
| M5 Documentation + demo | ⏳ |
