---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Eugene Potashkin", "Tech Lead"]
updated_at: "2026-11-27"
feature_size: "L"
---

# Test plan — tenant-aware-persistence

A request must be served from exactly one tenant's data, chosen by a source the caller cannot
forge, and anything that cannot establish a tenant must refuse rather than guess. The failure mode
is silent, so every criterion below is tested where its behaviour actually lives — not where it is
cheapest to assert.

## Levels

| Level | Scope | Strategy (generic — no tool names) |
|---|---|---|
| Unit | Pure logic: precedence rules, scope lifetime, startup configuration reading — no I/O. | In-memory, no external dependency. |
| Integration | The shared kernel against real databases it owns, driven through the real request pipeline in-process. | Ephemeral real dependencies — throwaway containers spun up per suite, state reset between tests. |
| Contract | The shape the service publishes versus the shape it returns. | Assert the real response against the agreed document; no hand-rolled stub of either side. |
| E2E | One full flow through the real entry point, with two tenants and their own databases. | The flow exercised end to end against ephemeral dependencies created and discarded by the suite. |
| Load | The numeric targets in the specification's §6. | The load tool already in your repo, or e.g. k6 or Locust. |

<!-- N/A: component, visual-regression and e2e-through-UI — no UI surface is declared. -->

## AC coverage

| AC (spec.md §5) | Test name (intent-based) | Level | Expected outcome |
|---|---|---|---|
| AC-01 happy path | caller is served their own tenant's data | integration | the answer contains that tenant's records and no other's |
| AC-01 happy path | caller reaches module data through the real pipeline | e2e | a request for a test module's data is served from the caller's tenant |
| AC-02 error | missing, unknown and disabled are refused alike | integration | all three refused, with responses identical in body, status and headers |
| AC-02 error | refusal body carries nothing that distinguishes the cases | contract | the body has exactly a code and a message, and no further fields |
| AC-02b error | refusal timing carries no signal | integration | over a thousand refusals of each kind, the two medians differ by no more than a millisecond |
| AC-03 authorization | credential wins over a request-supplied tenant | unit | the resolver returns the credential's tenant and ignores the request's |
| AC-03 authorization | a request-supplied tenant cannot move an authenticated caller | integration | the caller is served their credential's tenant, whatever the request carries |
| AC-04 authorization | the one configured request header is the only fallback source | integration | used when the credential is silent and the source is enabled; a tenant supplied by query, route or host is ignored |
| AC-04b authorization | the service warns when a caller may choose their own tenant | unit | a warning is recorded at startup naming the field and the consequence |
| AC-05 cross-context | a disabled tenant stops being served | integration | refused once its registry entry expires, served until then |
| AC-06 happy path | a module query returns only the current tenant's records | integration | records of the other tenant are absent, and the module's own code mentions no tenant |
| AC-06 happy path | a module written with no tenancy code is isolated anyway | e2e | the test module, registered through the production call, returns only the caller's data |
| AC-07 domain invariant | work without a tenant refuses rather than choosing one | unit | the attempt fails saying no tenant was established |
| AC-08 domain invariant | a scope serves one tenant for its whole life | unit | a second, different tenant on the same scope is refused; the same one again is accepted |
| AC-09 happy path | both runner entry points scope work per tenant | integration | the caller-named entry point runs only the tenants named; the estate-wide one runs every enabled tenant; each touched only its own database, and the run reports per tenant |
| AC-10 happy path | two tenants cannot see each other's records | e2e | a record written as one tenant is absent when read as the other |
| AC-11 happy path | the operator learns the reason the caller does not | integration | all three reasons recorded distinctly with the attempted identifier, while responses stay identical |
| AC-12 error | a disabled tenant's resources are released, even with no traffic | integration | the expiring entry triggers a re-read, connections are released after in-flight work ends, and nothing is released merely because the tenant went idle |
| AC-13 domain invariant | two tenants cannot be placed at one database | integration | the second write is refused when the normalised locations match — differing only by username, by casing, or by an implied versus explicit port |
| — (infrastructure) | the probes answer as the document says | contract | both probes match the published shape and need no credential |

Every criterion in §5 has at least one row. Two criteria — a caller reading their own data, and a
module query staying within its tenant — are exercised against a **minimal module defined in the
test project**, registered through the production registration call rather than a test-only
shortcut. Without that, the call every future module copies would ship untested.

## Edge cases / error paths

- **No tenant supplied at all** → refused, and refused before the registry is consulted, so it may
  be measurably faster than the other two. That reveals only what the caller already knows.
- **Unknown tenant identifier** → refused indistinguishably from a disabled one.
- **Disabled tenant, still within the staleness window** → still served. This is the accepted cost
  of not reading the registry on every request, not a defect.
- **The tenant field appears twice in a request** → treated as absent rather than picking one, so
  the choice is never made silently.
- **A new endpoint nobody added to the exemption list** → refused. The safe direction.
- **Registry unreachable** → tenants currently held keep being served; those whose entries expired
  are refused. Not every tenant fails.
- **A disabled tenant with no traffic at all** → still released, because entry expiry triggers the
  re-read rather than a request doing it. A test that only disables busy tenants would miss this.
- **A tenant's own database unreachable** → that tenant's requests fail; no other tenant is
  affected and the tenant is not treated as disabled.
- **A registered location asking for more connections than the service allows** → the service's
  figure wins.
- **Release racing an in-flight request** → the request completes first.
- **A thousand identifiers that are not enabled tenants** → nothing retained, no connection opened.
- **A connection string that yields no host or database** → the backfill refuses rather than
  writing an empty key under a unique index.

## Test data

- **Seed strategy:** factories producing registry rows matching the entity in `data-model.md` —
  identifier, name, location, connection string, enabled flag. Two tenants are the default fixture,
  because one tenant can never demonstrate isolation.
- **Integration dependency:** ephemeral real databases, created and discarded by the suite. The
  store is never mocked: the whole feature is about which database a request connects to, so a
  mocked store would let almost every test pass while proving nothing.
- **Cleanup boundary:** per test. State is reset between tests so ordering cannot mask a leak — a
  suite where test A's rows make test B pass is worse than no suite.
- **No real data:** hosts are local, credentials are the container's throwaway values, and no
  fixture uses a resolvable public domain or a plausible personal name.

## NFR validation (load)

- **Establishing an already-held tenant, p95 ≤ 5 ms and p99 ≤ 20 ms** → sustain 200 requests per
  second for 5 minutes against a tenant-scoped probe and the liveness probe **alternately**,
  differencing the i-th pair, with the tenant already held throughout; assert the 95th and 99th
  percentiles of those per-request differences.
- **Establishing a tenant not currently held, p95 ≤ 50 ms** → the same alternating pairing, with
  each tenant named once so every request is a first one; assert the 95th percentile. This figure
  is mostly registry latency, which the service does not control — it bounds the cold path rather
  than letting it hide behind the warm one.
- **Connections held per tenant ≤ 4** → drive 20 concurrent operations for one tenant for 2
  minutes, with that tenant registered at a location asking for 50; assert the database server
  reports no more than 4 connections for it throughout.
- **Concurrency beyond the pool waits rather than growing** → drive 8 concurrent operations for one
  tenant for 1 minute; assert work waits and then fails at 15 seconds, and that no fifth connection
  is opened.
- **Headroom against the server's limit** → compute the tenant count from the rule
  `((active tenants per copy × 4) + 2) × copies + 4 ≤ 80% of the limit` for the test server, run
  that many tenants active for 5 minutes, and assert total connections stay within the budget and
  that no request fails for want of a connection. The count is computed, never quoted — a figure
  written here would go stale the moment any input changes.

## CI placement

- **On every pull request:** unit, contract, and integration. Integration is included deliberately
  despite the container cost — nine criteria live there, including every one about isolation, and a
  pipeline that defers them is a pipeline that finds cross-tenant leaks late.
- **On a schedule or before release:** load, and the end-to-end suite if its runtime grows beyond
  the 60-second budget the specification sets.

## Known limits of this plan

- The refusal-timing comparison runs **in-process**, so it measures the service's own behaviour
  rather than what an observer would see across a network. A systematic difference shows up either
  way; a difference smaller than in-process noise would not. The criterion asks for exactly this
  comparison under identical conditions, which in-process satisfies.
- Two criteria depend on a module defined only in the test project. They prove the registration
  call and the isolation it provides; they cannot prove that a real module's author will use it.
  An architecture test asserting no module reads the tenant context directly covers that instead.
