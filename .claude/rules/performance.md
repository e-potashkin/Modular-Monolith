---
paths:
  - "**/*.cs"
---

# Performance

## EF Core read path

- A read-only query is untracked. Do not take a tracking query for a read and do not re-apply `AsNoTracking` where the repository already did.
  **One sanctioned exception:** a command whose read may be followed, in the same request, by a
  write to the row it read takes one tracking read rather than an untracked read plus a second
  tracked one. `PlaceOrderCommandHandler`'s check-before-execute is the worked example — a retry
  that owes follow-up work re-raises on the aggregate it just read, and two reads would put the
  command over the round-trip budget spec §6 sets for it. The read is still a read: on the happy
  path it tracks nothing, because it finds nothing, and on a healthy retry it tracks one
  aggregate it never modifies. A query handler has no such follow-on write and stays untracked.
- **Project before materialising**: `.Select(x => new Dto(...))` so SQL fetches only the columns needed. Returning entities from a query handler couples the schema to the API and over-fetches.
- `Include()` without a projection loads whole graphs into memory. If the query needs three columns from the related entity, project instead.
- A paginated endpoint runs a **separate count query**, never a `COUNT(*)` embedded in the row query.
- For large or unbounded data prefer **keyset pagination** — `WHERE sortKey < @lastSeen ORDER BY sortKey DESC LIMIT n` — over `OFFSET`, which scans every skipped row.
- A hot, fixed-shape read called at high rates can use `EF.CompileAsyncQuery` as a `static readonly` delegate in the repository. Expect a modest latency win on micro-queries and none where SQL execution dominates. Measure before reaching for it.

## Caching

There is no caching layer in this skeleton. Redis appears only as a health-checked dependency. Before adding one:

- Put it behind an abstraction in the shared kernel rather than scattering a client through modules.
- Prefer event-driven invalidation over guessing a TTL. A TTL is the fallback and should be business-driven — how stale may this be? — not a default constant.
- Whatever you choose needs stampede protection; do not hand-roll a `SemaphoreSlim` around a rebuild.

## Database connections

- The pool is per unique connection string, per process. Keep the maximum conservative and never raise it as the first response to a timeout.
- Required concurrency is roughly requests per second times average query time in seconds. Fix the slow query first: shrinking query time shrinks the pool you need.
- Keep transactions and connections short-lived. `await using` for anything created by hand.

## Payload and serialisation

- A DTO carries only the fields the consumer needs. Never serialise an EF entity.
- Stream a large payload rather than buffering it.

## Logging and telemetry cost

- Use the `[LoggerMessage]` source generator on hot paths — per-request behaviours, per-event code. It keeps the call allocation-free with a compile-time format. Skip it for one-shot startup code, where the allocation does not matter.
- No expensive structured logging inside a per-row loop. Log a per-batch summary.
- A custom span is for a business operation, named for intent — not for wrapping every method. Budget a handful per request: the use case, plus each external boundary that matters.
- Attribute discipline: a few bounded values per span. A high-cardinality value — an entity id, a request id — belongs in a log correlated by trace id, never as a span attribute or a metric dimension.
