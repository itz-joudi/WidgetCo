# ADR-001: Polyglot persistence (one store per kind of data)

**Status:** accepted · **Date:** 2026-11-15

## Context
The scenario contains five kinds of data with different shapes and access patterns: a relational product catalog
"in a traditional SQL database", binary product images, user information that is shared with another department,
a high-volume stream of orders that is the peak-hour bottleneck, and anonymous reviews that marketing will analyse
later. One database for everything would force the same compromise on all of them.

## Decision
- Catalog → **Azure SQL Database** (relational, constraints, read-heavy).
- Images → **Blob Storage**; SQL keeps only blob name, type and size.
- Users → **Table Storage**, in their own table behind `IUserDirectory`.
- Orders, the metric read model and reviews → **Cosmos DB for NoSQL**, one container per access pattern.
- Order commands → **Queue Storage**.

Each store sits behind a port in the Application layer, so the business code does not know which technology is used.

## Consequences
- + Every data type gets the scaling model that fits it (RU/s per container, vCores, automatic partitioning).
- + Failures and load are isolated: a spike of order writes cannot slow down catalog reads in SQL.
- − No cross-store transactions. Handled explicitly: queue + idempotent consumers for orders, a compensating blob
  delete when the SQL save of image metadata fails, an address snapshot instead of a join to users.
- − More services to operate and secure. Mitigated by Bicep (one template) and managed identity everywhere.

## Alternatives considered
- **Everything in Azure SQL**: simplest, but order writes would scale only vertically and compete with the catalog;
  images in SQL would bloat the database and backups.
- **Everything in Cosmos DB**: possible, but the scenario explicitly names SQL for the catalog, and the relational
  catalog gains nothing from it.
