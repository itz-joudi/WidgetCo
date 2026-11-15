# ADR-002: Orders in Cosmos DB, partition key `/customerId`

**Status:** accepted · **Date:** 2026-11-15

## Context
Order placement is the peak-hour bottleneck. The order store must scale writes horizontally, and its two main read
patterns are "get this order" and "list this customer's orders, newest first". In Cosmos DB the partition key
decides how writes spread and whether a query touches one partition or all of them, and it cannot be changed later
without migrating the data.

## Decision
Store orders in the Cosmos container `orders` with partition key **`/customerId`**. Embed the order lines and the
shipping address; snapshot product name and price. Opt-in indexing: only `/customerId`, `/orderDate`, `/status`.

## Consequences
- + High cardinality → writes spread evenly over physical partitions; no hot "today" partition.
- + "Get order" is a **point read** (*measured* 1 RU) and "my orders" a single-partition query (*measured* 3.29 RU),
  because the API routes always carry the customer id.
- + One customer stays far below the 20 GB / 10,000 RU/s limit of a logical partition.
- + Lean index → cheaper writes (*measured* 6.67 RU per create, 10.67 RU per replace).
- − Queries across customers (e.g. "all orders of today") are cross-partition. They are not needed by the shop; the
  metric is served by a separate read model (ADR-005).
- − A very large B2B customer could in theory become hot; the fix would be a hierarchical key
  (`/customerId`, `/orderMonth`).

## Alternatives considered
| Key | Why not |
|---|---|
| `/id` | Perfect spread, but "my orders" becomes a fan-out query over every partition |
| `/orderDate` (day) | All writes of the day hit one partition: the opposite of what peak hours need |
| `/status` | Two or three values: extreme hot partitions, and the key changes when the order ships |
| Orders embedded in a customer document | Unbounded growth, 2 MB item limit, every new order rewrites the whole document |
