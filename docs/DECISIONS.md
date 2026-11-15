# Implementation decisions log

The big architecture decisions have their own [ADRs](adr/). This log records the smaller technical decisions and
problems that came up while building and deploying the PoC, and how they were solved.

## Platform and tooling

| Topic | Decision | Why |
|---|---|---|
| Runtime | .NET 10 (LTS) for every project, pinned with `global.json` (`10.0.100`, `latestFeature`) | .NET 8 and 9 are out of support since 10 Nov 2026; the pin prevents a newer installed SDK (.NET 11) from being used |
| Functions model | **Isolated worker** (`Microsoft.Azure.Functions.Worker` 2.x, `FunctionsApplication.CreateBuilder`) | The in-process model is out of support since 10 Nov 2026 |
| Package versions | Microsoft runtime packages pinned to **10.0.x** | NuGet already has 11.0.x versions (EF Core, Mvc.Testing) that target .NET 11 |
| MediatR | Pinned to **12.5.0** | Last version under the Apache 2.0 licence; 13+ needs a licence key |
| Assertions | Shouldly instead of FluentAssertions | FluentAssertions 8+ is commercial |
| Build quality | `Nullable`, `ImplicitUsings` for all projects; `TreatWarningsAsErrors` for everything under `src/` | Zero warnings is part of the definition of done |
| Telemetry | OpenTelemetry + Azure Monitor exporter in both hosts (`Azure.Monitor.OpenTelemetry.AspNetCore` in the API) | API and Functions logs, including the RU log lines, end up in the same Application Insights tables |
| EF Core tooling | `dotnet-ef` as a local tool (`dotnet-tools.json`) + `DesignTimeDbContextFactory` | Migrations can be created without a database or password |

## Business logic

| Topic | Decision | Why |
|---|---|---|
| Timestamps | `orderDate` and `shippedDate` are stamped by the **API at request time** and carried in the queue message | If the Function used "now", a queue backlog at peak hours would inflate the "order processed" metric. It also makes replays detectable: same timestamp = replay (ignored), other timestamp = real second shipment (rejected) |
| Ship pre-check | `ShipOrder` does a 1 RU point read before enqueueing | The caller gets an immediate 404 (unknown / not yet stored) or 409 (already shipped) instead of a message that can never succeed |
| Function failures | Not found / ETag conflict → **throw** (retry, poison queue after 5). Business-rule violation → outcome `Rejected`, message completed | Retrying only helps for temporary problems |
| Error mapping | 400 validation, 404 not found, 409 conflict/concurrency, **422 business rule**, 500 without details | One central exception handler; controllers contain no try/catch |
| Id generation | GUID v7 (time-ordered) for orders and reviews; **random GUID v4** for users, products and images | Cosmos hashes partition keys, so v7 is harmless there. Table and Blob Storage partition by key **range**: time-ordered keys would create an append-only hot partition. Guarded by a test |
| Image consistency | Domain rules checked before upload; blob **deleted again** if the SQL save fails | Two stores, no distributed transaction: a compensating action prevents orphaned blobs |
| Port split | `IProductImageStore` (write) and `IProductImageUrlSigner` (read) | Query handlers may only depend on read ports (architecture test) |
| Logging behaviour | No MediatR `LoggingBehavior` | ASP.NET Core and the Functions host already log request durations; the important logging (RU) is in the data tier |

## Data tier

| Topic | Decision | Why |
|---|---|---|
| Indexing | **Opt-in**: exclude `/*`, include only filtered/sorted paths | Cheaper writes; new fields are not indexed by accident |
| RU logging | One Cosmos `RequestHandler` logs the charge of **every** call as structured fields | Central, cannot be forgotten in a repository |
| Continuation tokens | Returned Base64Url-encoded; invalid token → 400 | Cosmos tokens are JSON and break in query strings |
| Catalog cache | Decorator: lists 30 s, positive "exists" checks 5 min; details not cached | Details carry the concurrency version and fresh SAS links |
| Store creation | Locally: `StoreInitializer` at API startup (Development only). Azure: Bicep | The deployed app needs no permission to create infrastructure |
| Change-feed trigger | `CreateLeaseContainerIfNotExists = false`, `StartFromBeginning = true`, `MaxItemsPerInvocation = 100`, default 5 s polling | With Cosmos data-plane RBAC the app cannot create containers; every poll costs RUs |
| Queue messages | Queue triggers bind to `string` and deserialize with the same JSON options the API writes with | A contract test proves that API output = Function input |
| App setting names | Double underscore (`Cosmos__AccountEndpoint`) in Functions and App Service | `:` is not allowed in app setting names on Linux |

## Local development

| Topic | Decision | Why |
|---|---|---|
| Editor | VS Code tasks / launch configurations for "API + Functions" | Replaces Visual Studio's "multiple startup projects" |
| Secrets | `scripts/set-dev-secrets.ps1` writes local connection strings to `dotnet user-secrets` and generates the Functions `local.settings.json` (git-ignored) | No passwords in git. The script contains Microsoft's **public** Cosmos emulator key, which is identical on every machine and not a secret |
| Emulator TLS | The Cosmos emulator serves the developer's trusted ASP.NET dev certificate (`scripts/setup-dev-cert.ps1`) | The Functions host validates TLS and cannot skip it. The emulator's own certificate is signed by a CA that ships in a public image, so trusting it would be unsafe. Result: **no certificate-validation bypass anywhere in the code** |
| Emulator limitation | Paging verified on Azure | The vNext emulator ignores `MaxItemCount` and returns all items without a continuation token |

## Azure deployment

| Topic | Decision | Why |
|---|---|---|
| Region | **Italy North** | The Azure for Students subscription has 0 App Service quota (F1 and B1) in Germany West Central and Poland Central; data and compute stay in one region |
| Zero cost | Cosmos free tier + `totalThroughputLimit: 1000`, SQL free offer with `AutoPause` on exhaustion, App Service F1, Flex Consumption without always-ready instances, Log Analytics cap 0.1 GB/day | Verified on the live resources after deployment |
| No secrets | Cosmos `disableLocalAuth`, storage `allowSharedKeyAccess: false`, SQL Entra-only, managed identities + least-privilege RBAC | See [ADR-006](adr/ADR-006-managed-identity-no-secrets.md) |
| Publishing | API zip built with `tar`; Functions published with Core Tools | Windows PowerShell 5.1 `Compress-Archive` writes backslash paths that Linux cannot unpack; `az functionapp ... config-zip` did not work reliably for Flex Consumption |
| Measurements | RU and latency numbers collected from Application Insights and Azure Monitor | [MEASUREMENTS.md](MEASUREMENTS.md); the emulator does not report real RU charges |
