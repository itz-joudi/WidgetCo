# ADR-006: Managed identity everywhere, no secrets

**Status:** accepted · **Date:** 2026-11-15

## Context
The PoC talks to five Azure services. The usual approach (account keys and SQL passwords in connection strings)
means secrets in app settings that can leak through git, logs or screenshots, and that are hard to rotate. User data
is also shared with another department, which calls for fine-grained, revocable access.

## Decision
- The API and the Functions each get a **system-assigned managed identity** and use `DefaultAzureCredential`.
- **Local authentication is switched off** where Azure allows it: Cosmos DB `disableLocalAuth: true`, storage
  `allowSharedKeyAccess: false`, Azure SQL **Entra-only** authentication.
- **Least-privilege RBAC** per identity, declared in `infra/modules/roles.bicep`:
  API = Blob Data Contributor, Queue Data **Message Sender**, Table Data Contributor, Cosmos Data Contributor,
  SQL `db_datareader` + `db_datawriter`. Functions = Blob Data Owner (host), Queue Data Contributor, Cosmos Data
  Contributor. Other department = Table Data Reader on `Users` only.
- Image links are **user-delegation SAS** (signed via Entra ID, 15 minutes, read-only).
- Locally: emulators only; passwords in `dotnet user-secrets` and git-ignored files.

## Consequences
- + No secret exists that could leak: app settings contain only endpoints (verified with a secret scan before
  every commit).
- + Access is per identity and auditable; the API cannot even read or delete queue messages.
- + The same code runs locally (connection strings to emulators) and in Azure (identities); the switch is configuration.
- − More setup: role assignments, a contained SQL user for the API identity (`scripts/setup-azure-sql.ps1`), and
  role propagation can take a few minutes after deployment.
- − The Azure portal's data explorers need RBAC for the person deploying too (granted in Bicep for the demo).

## Alternatives considered
- **Connection strings in Key Vault**: better than plain app settings, but still long-lived secrets that need rotation.
- **SQL authentication with a password**: simpler to set up, but it is exactly the kind of secret this ADR removes.
