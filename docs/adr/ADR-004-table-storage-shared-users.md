# ADR-004: Users in Table Storage behind their own boundary

**Status:** accepted · **Date:** 2026-11-15

## Context
"As Widget and Co is part of the conglomerate Wiley and Co the user info is shared with another department."
The other department must be able to read user data without getting access to the shop's orders, catalog or
reviews. The shop itself only needs to look up a customer by id (address for the order) and register new users.

## Decision
- Users live in their own **Table Storage** table `Users`, reached only through the port `IUserDirectory`.
- Key design: **PartitionKey = userId** (random GUID v4), **RowKey = "profile"**: every lookup is a point query.
- Access for the other department: the role **Storage Table Data Reader, scoped to the `Users` table only**
  (`usersTableReaderPrincipalId` in `infra/modules/roles.bicep`).
- Orders keep only `customerId` plus an **address snapshot**.

## Consequences
- + Clear data boundary: sharing users never exposes shop data; access is per identity, revocable and audited.
- + Point queries are the cheapest and fastest Table operation; one user per partition means no partition ever
  approaches the 2,000 entities/s target.
- + Random ids avoid the "append-only" hot partition (Table Storage partitions by key range).
- + The shop depends on an interface: in production this would likely be the conglomerate's identity platform
  (Microsoft Entra ID / External ID) and only the adapter changes.
- − No secondary indexes: "find user by e-mail" or "is this e-mail taken?" need an extra index row
  (PartitionKey = normalised e-mail). Not built in the PoC.
- − No relational integrity between orders and users; acceptable, because an order must keep its own address anyway.

## Alternatives considered
- **A `Users` table in the shop's SQL database**: joins are easy, but giving another department access to the shop
  database is exactly the coupling the scenario warns about.
- **Cosmos DB container for users**: works, but costs RUs for a simple key-value workload; Table Storage is cheaper
  and its access model is simpler to share.
- **Table-scoped SAS token**: possible, but a long-lived token is a shared secret that is hard to revoke per user;
  RBAC with Entra identities is preferred.
