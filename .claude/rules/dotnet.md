---
paths:
  - "**/*.cs"
  - "**/*.csproj"
---

# .NET runtime, async and DI

## Async guardrails

**Never:**
- `async void` — the exception is unobservable and takes the process down. Always `async Task`.
- Sync-over-async: `.Result`, `.Wait()`, `.GetAwaiter().GetResult()` — deadlock and thread-pool starvation.
- `Task.Run` inside a request handler. Slow work belongs behind an integration event or a background service.
- Unbounded fan-out (`Task.WhenAll` / `Parallel.ForEachAsync` over many items) against the database or HTTP — cap it with `MaxDegreeOfParallelism` or a `SemaphoreSlim`.
- `new HttpClient()` — use `IHttpClientFactory` with a typed or named client, and give every outbound call an explicit timeout.
- Fire-and-forget. The exception vanishes and there is no backpressure.

**Always:**
- `PeriodicTimer` with `WaitForNextTickAsync` for a polling background service, so ticks cannot overlap. Not `while (true) { await Task.Delay(...); }`.
- `IAsyncEnumerable<T>` with `[EnumeratorCancellation]` for streaming sequences.
- `CancellationToken` on every async method, passed through to the call it wraps.
- `Task` by default. `ValueTask` only after profiling shows allocation pressure on a hot path that usually completes synchronously.

`ConfigureAwait(false)` is the repository's convention in library code — `MigrationRunner` and the host use it. ASP.NET Core has no `SynchronizationContext`, so it buys no safety in request paths; follow the surrounding file rather than adding it as churn.

## Background services

- Never inject a scoped service — a `DbContext`, a repository — into a `BackgroundService` constructor. That is a captive dependency. Take `IServiceScopeFactory` and create a scope per iteration.
- Treat `OperationCanceledException` on shutdown as normal. Pass `stoppingToken` everywhere.

## DI lifetimes

| Lifetime | Use for |
|---|---|
| Transient | Lightweight stateless services |
| Scoped | Per request: handlers, repositories, `DbContext` |
| Singleton | Thread-safe shared state: channels, `IHttpClientFactory` artifacts |

- **Never inject scoped into singleton.** It leaks memory and bleeds state between requests.
- A module's `DbContext` is registered scoped and **never pooled** — a recycled context can carry state from one unit of work into the next. `AddModuleDataAccess` does this for you; do not re-register it.
- One interface with several implementations chosen by a key: prefer keyed services (`AddKeyedTransient` + `GetRequiredKeyedService`) over a `switch` in a factory.
- Modules never re-register shared infrastructure. The host registers it once.

## Configuration

- Bind options with `AddOptions<T>().BindConfiguration(...).ValidateDataAnnotations().ValidateOnStart()`, so a misconfiguration fails at startup rather than on first use.
- Cross-property or dependency-aware validation goes in an `IValidateOptions<T>` registered as a singleton. It is unit-testable and several validators aggregate into one failure.

## Time

- Inject `TimeProvider`; never `DateTime.Now`. UTC only.
- Prefer `DateTimeOffset` over `DateTime` in contracts and logs — the offset is unambiguous.

## struct, class or record

Choose by intent, not habit.

| Intent | Type |
|---|---|
| Command, query, DTO — a data bundle compared by content | `record`, positional |
| Entity or aggregate — identity, lifecycle, mutation through methods | `class`, deriving `Entity` / `AggregateRoot` |
| Small immutable value compared by content | `readonly record struct` |

- Never use a `record` for an EF entity. Value equality on an identity-bearing object is wrong, and EF needs mutable tracked state.
- A mutable struct is a bug factory: copies mutate silently. If you write one, make it `readonly` and keep it small.
- `ref struct` and `Span<T>` views are out of scope here. Introduce them only for a measured hot path, confined to infrastructure internals.
