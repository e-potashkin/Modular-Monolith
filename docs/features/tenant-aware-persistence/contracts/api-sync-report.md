# API sync report — tenant-aware-persistence — 2026-11-27

**Interface kind: HTTP, from `sad.md` frontmatter `target_surfaces: [backend-service]`** — read, not
re-derived.

**This increment defines no resources.** It defines the request behaviour every future operation
inherits: how the tenant is established, what happens when it cannot be, and which operations are
exempt. The only operations described are the two probes, because until the first module arrives
they are the only operations that exist. The components are the load-bearing part — a module's
endpoints will reference them rather than restate them.

No `events.md`. This increment has no asynchronous messaging: the per-tenant runner is in-process,
and the consumer-side pipeline hook is deferred to the increment that adds a broker (ADR-0010).

## Field origins

| Path | Origin | Confidence |
|---|---|---|
| `getLiveness` → 200 body | Observed from the running service | **verified** — called it, got `Healthy` |
| `getReadiness` → 200 body | Observed from the running service | **verified** — called it, got `Healthy` |
| `getReadiness` → 503 body | Observed with a dependency stopped | **verified** — stopped the cache, readiness returned 503 `Unhealthy` while liveness stayed 200 |
| `getLiveness`, `getReadiness` → `security: []` | ADR-0008's exemption list | derived |
| `TenantNotEstablished` → single code for three cases | spec §5 AC-02, AC-02b, AC-05; sequence F2 | derived |
| `TenantNotEstablished` → no `details` | spec §5 AC-02 — anything here would distinguish the cases | derived |
| `TenantCredential` → credential always wins | spec §5 AC-03; ADR-0008 | derived |
| `TenantHeader` → fallback only, configurable name | spec §5 AC-04, AC-04b | derived; the default name is this contract's choice |
| `Error.code` → `module.error_name` pattern | contract convention | convention |
| `Error.message` → 512 characters | contract convention — a message that stays loggable in one line | convention |
| `Error.details` → optional object | contract convention | convention |
| `Page.*` | contract convention — defined so the first module does not invent its own | convention |

No field traces to a `data-model.md` column, and that is correct: nothing this contract carries is
persisted. The registry's one changed column, `Location`, is deliberately **not** exposed — it is
derived from a credential and never leaves the service.

## Drift checklist — forward

| Check | Result |
|---|---|
| Endpoint ↔ model | **N/A, stated.** No operation carries a persisted field. The data-model change is internal to the registry and reaches no response |
| Error code ↔ repository | **Flagged, accepted.** `tenant.not_established` and `auth.unauthorized` exist nowhere yet; there is no code registry because no module has needed one. Implementation owes their definition. `tenant.not_established` must remain the single code for all three refusal cases |
| Validation ↔ constraint | **Flagged, accepted.** The 512-character message bound and the `Page` wrapper are contract conventions with no column behind them, recorded as such above |
| OpenAPI ↔ sequence | **Pass.** Sequence F2's three refusal branches converge on one response, which is what the contract describes. F5's refusal uses the same response |

## Drift checklist — back-feed

| Check | Result |
|---|---|
| Every criterion maps to an operation or response | **Partially, by sequence.** AC-02, AC-02b, AC-05 → `TenantNotEstablished`. AC-03, AC-04, AC-04b → the two security schemes. AC-01 and AC-06 have **no operation**, accepted: they need a module endpoint, and Orders and Inventory arrive at roadmap steps 4 and 8. AC-07 to AC-10, AC-12 and AC-13 have no HTTP surface at all — background work, a test, and a store constraint |
| AC-11 deliberately absent from the contract | **Correct.** What the operator sees must NOT appear in any response; showing it would undo AC-02 |
| Every operation maps to a user story | **Flagged, accepted.** Neither probe traces to a §4 user story. Both trace to ADR-0008's exemption list, which is deliberate — writing a user story for a liveness probe would be ceremony, while the exemption itself matters, because an endpoint nobody exempts is refused |
| Every sequence branch has a response | **Pass.** F2 and F5 are the only flows with a caller-visible branch; both resolve to `TenantNotEstablished` |

## Findings — all four resolved, none outstanding

1. **New error codes.** Accepted as introduced here; implementation owes their definition.
2. **Fields with no column origin.** Accepted; recorded as contract conventions.
3. **Probes without a user story.** Accepted as infrastructure traced to ADR-0008.
4. **Two criteria with no operation.** Accepted as deferred to the module contracts at roadmap
   steps 4 and 8.

## Lint

`spectral` is not installed on this machine, so the document was validated structurally instead:
it parses as YAML, declares OpenAPI 3.1.0, every `$ref` resolves, both operations declare an
explicit empty security requirement, and no example carries a real name, address or credential.
Wiring `spectral` into the repository's check target is worth doing before the first module's
contract is written.
