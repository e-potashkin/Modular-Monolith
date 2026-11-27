# Epic — tenant-aware-persistence

> **Spec:** [spec.md](../spec.md) · **Design:** [sad.md](../sad.md) · **Data model:** [data-model.md](../data-model.md) · **API:** [openapi.yaml](../contracts/openapi.yaml) · **ADRs:** [adr/](../adr/)

## Goal

Give a service built from this skeleton the ability to serve a request on behalf of one tenant,
reading and writing only that tenant's data, with no module writing any code about tenants. The
registry, the tenant context and the migration pass already exist; this epic adds establishing the
tenant at the edge, the data access a module consumes, a way for background work to name its
tenant, and a test that demonstrates isolation rather than asserting it.

## Scope

- **In:** the shared kernel's tenancy, persistence and request-handling layers, the host's
  composition, and the test projects. One registry column changes.
- **Out:** provisioning tenants, authentication itself, authorization within a tenant, relocating a
  tenant, cross-tenant reporting, and tenant scoping of the shared cache, document store and blob
  storage — all declared non-goals in `spec.md` §3.

## Task map

```mermaid
flowchart LR
    T1["T1 migration"]
    T2["T2 infra"]
    T3["T3 infra"]
    T4["T4 app"]
    T5["T5 infra"]
    T6["T6 ports"]
    T7["T7 ports"]
    T8["T8 ports"]
    T9["T9 app"]
    T10["T10 wiring"]
    T11["T11 tests"]
    T12["T12 tests"]
    T13["T13 tests"]
    T14["T14 docs"]
    T1 --> T3
    T3 --> T5
    T4 --> T5
    T2 --> T6
    T4 --> T6
    T6 --> T7
    T6 --> T8
    T2 --> T9
    T4 --> T9
    T5 --> T10
    T6 --> T10
    T9 --> T10
    T10 --> T11
    T10 --> T12
    T10 --> T13
    T10 --> T14
```

Five waves. Wave 1 is three independent starts; wave 5 is four tasks that can run together once the
host is composed.

## Tasks

See [tracker.md](./tracker.md) for status. Machine contract: [tasks.json](../tasks.json).

| # | Task | Layer | Blocked by | DoD (short) |
|---|---|---|---|---|
| T1 | Give the registry a credential-free location column and make it unique | migration | — | The staged pairs are promoted, and the generated migration applies and reverts cleanly |
| T2 | Cache the tenant registry with an absolute expiry | infra | — | A test disables a tenant under sustained traffic and asserts refusal within the window |
| T3 | Hold one connection pool per tenant, sized by the service | infra | T1 | A test registers a tenant asking for 50 connections and asserts the server shows at most 4 |
| T4 | Make a scope carry one tenant for its whole life, and refuse work without one | app | — | A test asserts a second, different tenant on one scope is refused |
| T5 | Give a module tenant-aware data access from one registration call | infra | T3, T4 | A test registers a module context with this call and asserts a query returns only the current tenant's rows |
| T6 | Establish the tenant before routing, or refuse identically | ports | T2, T4 | A test asserts the credential wins when both sources name a tenant |
| T7 | Warn at startup when a caller may choose their own tenant | ports | T6 | A test asserts the warning is recorded when the setting is on |
| T8 | Record why a request was refused without telling the caller | ports | T6 | A test asserts all three reasons are recorded distinctly |
| T9 | Run background work for every tenant under the migration failure policy | app | T2, T4 | A test asserts a first-tenant failure stops the run and attempts no other tenant |
| T10 | Compose the host so the tenancy pieces run in the right order | wiring | T5, T6, T9 | The host starts, the probes answer, and a tenant-scoped request reaches a module |
| T11 | Prove isolation with two tenants against databases the test creates | tests | T10 | The suite creates two tenant databases, exercises both, and discards them |
| T12 | Prove unknown and disabled tenants cannot be told apart by timing | tests | T10 | The test asserts medians within one millisecond over 1000 samples each |
| T13 | Prove the connection figures are the service’s, not the registry’s | tests | T10 | Each of the five assertions above has its own test and passes |
| T14 | Write down what a module author must do, and what they must never do | docs | T10 | A reader can add a tenant-aware module from this document alone |

## Risks / Hard rules

- **No connection bound holds across copies of the service.** The per-tenant figure times the copy
  count is the real number, and no copy knows that count — `sad.md` §11 R1.
- **Migrations must be backward compatible.** The failure policy leaves the estate briefly mixed,
  so a migration that drops or renames a column breaks tenants that have not migrated — `sad.md` §11.
- **The exemption list is of exemptions, not inclusions.** Forgetting to exempt a probe breaks it
  loudly; forgetting to include an endpoint would leak silently — ADR-0008.
- **Never pool the data access objects.** Pooling recycles objects that can carry state across a
  tenant boundary, and owns no connections — ADR-0007.
- **Release connections on disable or relocation only** — never on idleness, never on a count.
- **One refusal code for all three cases.** Splitting it would reveal which tenant identifiers
  exist — `spec.md` §5 AC-02.
- **A module writes no tenancy code.** If a task needs a module to mention tenants, the task is
  wrong — ADR-0009.
