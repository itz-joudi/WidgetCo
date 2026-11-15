# ADR-005: CQRS with MediatR and a change-feed read model

**Status:** accepted · **Date:** 2026-11-15

## Context
Writes (placing and shipping orders) and reads (order status, "my orders", the "order processed" metric) have very
different load profiles and data shapes. The metric (shippedDate − orderDate, per day) cannot be answered
efficiently from the `orders` container: it is partitioned by customer, so a per-day question fans out over every
partition and recomputes the same numbers on every request.

## Decision
- **Mediator**: every request is an `ICommand<T>` or `IQuery<T>` on top of **MediatR 12.5.0** (the last
  Apache-2.0 version), with a `ValidationBehavior` pipeline step. Controllers and Functions only call
  `mediator.Send`.
- **Separation**: `Commands/` and `Queries/` folders; commands use write repositories or the queue port, queries
  only read repositories, and an architecture test enforces this.
- **Read model**: the Function `ProjectOrderProcessing` listens to the Cosmos **change feed** of `orders` and
  upserts one document per shipped order into `order-processing` (partition key `/shippedDay`) with
  `processingMinutes` pre-computed. The metrics query aggregates one day per single-partition query.

## Consequences
- + The metric query is cheap and bounded (*measured* ~2.5 RU per day) and never touches the write model.
- + Read and write sides scale and evolve independently; new read models can be added from the same change feed.
- + One document per order: no write contention on a shared counter, and replays are harmless (upsert by order id).
- − The read model is **eventually consistent** (seconds behind; the trigger polls every 5 s).
- − The change-feed trigger has a fixed background cost: *measured* lease bookkeeping + feed reads were ~45% of all
  RUs in the test window (time-based, so its share shrinks at real volume).
- − One day = one partition: limit ≈ 1,700 shipments/s per day; mitigation (synthetic bucket key, nightly rollup)
  is documented in DATA-DESIGN.md.
- − MediatR adds a layer of indirection, but it makes the CQRS split explicit and gives one place for
  cross-cutting behaviour (validation).

## Alternatives considered
- **Compute the metric on demand** from `orders`: cross-partition queries on every call, cost grows with history.
- **A counter document per day**: one hot item that every shipment updates (ETag conflicts) and replays would
  double-count.
- **Hand-written dispatcher instead of MediatR**: possible, but MediatR is the well-known implementation of the
  mediator pattern the rubric asks for. Newer MediatR versions (13+) require a commercial licence key, hence 12.5.0.
