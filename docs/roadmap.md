---
status: living
updated_at: "2026-12-22"
---

# Roadmap — Modular-Monolith

> **A decomposition, not a promise.** The overall idea broken into incremental steps: what each
> step is, where it comes from, how big it is — or that nobody has looked at it yet — and in which
> order, and parallel lanes, we walk them. **No dates** (except shipped history), **no scores** —
> order is the prioritization. The *solution* for any step lives in its `docs/features/<slug>/`
> spec, not here.

## Destination

A new .NET service can be started from this repository with module boundaries, per-module
migrations and the cross-cutting toolkit already working, and no vendor dependencies anywhere in
the solution. Tenancy is deliberately absent: a service that needs it brings a package and picks
its own isolation model — [ADR-0011](./adr/0011-tenancy-is-not-part-of-the-skeleton.md).

## Steps

**Status** is one of: `idea` (named, not yet specified) · `spec'd` (a written specification
exists) · `building` (work in progress) · `built` (shipped on `main`) · `proven` (built *and*
exercised by something that would fail if it broke) · `shipped` (delivered and verified; the row
under [Shipped](#shipped) links it) · `closed` (will not be built; the row says why).

| # | Step | Source | Size | Status |
|---|---|---|:---:|---|
| 1 | Bootable skeleton — solution, build configuration, API host, local infrastructure, continuous integration and the architecture-test harness | idea-brief.md §5 Out of scope | M | built |
| 2 | Per-module persistence — one `DbContext` per module against one database, `core` schema, module-owned migrations with each history table in its own schema, `migrate` start mode and its failure policy | idea-brief.md §2 Problem | M | proven — Orders uses it, and `verify-migration.sh` applies and reverts two modules' migrations against a real server, asserting a history table per schema |
| 3 | Module generator — one command creates a wired, building, migrating module, and produces the Orders module itself → [`docs/features/module-generator/`](./features/module-generator/) | idea-brief.md §5 Out of scope | M | proven — eight verification scripts and five continuous-integration jobs, including the generator on Windows and macOS |
| 4 | Orders module, write side — aggregate, domain events, repository, validation, own schema, own migrations, endpoints → [`docs/features/orders-write-side/`](./features/orders-write-side/) | idea-brief.md §7 Recommendation | L | shipped — merged as pull request #3. Step 10 then replaced the example it built |
| 5 | Service-to-service messaging — integration events, outbox, broker, idempotent consumer. Two modules of one process do not use it | idea-brief.md §7 Recommendation | L | idea |
| 6 | Cross-cutting toolkit — decide the feature set and the fidelity of each | idea-brief.md §5 Out of scope | S | idea |
| 7 | Use-case template — command, query, handler and validator inside an existing module | idea-brief.md §5 Out of scope | S | idea |
| 8 | Inventory module, read side — queries, pagination, caching, a stock projection fed by Orders | idea-brief.md §7 Recommendation | M | closed — superseded by step 10. The Catalog took the paginated read, and caching gets no example |
| 9 | Cross-cutting toolkit — build it → see [Not yet specified](#not-yet-specified) | idea-brief.md §5 Out of scope | fog | idea |
| 10 | Example modules reworked — Catalog (upstream) and Orders (downstream), one service contract call and one in-process module event between them, simple aggregates and flat handlers; removes the follow-up machinery, the caller reference and the concurrency token → [`docs/features/example-modules-catalog-orders/`](./features/example-modules-catalog-orders/) | owner review of step 4, 2026-12-22 | L | shipped |

> **Step 10 was added on 2026-12-22 and reaches back into steps 4, 5 and 8.** The owner reviewed
> the merged write side and found the example harder to read than the production code it follows.
> Step 10 replaces the Orders example that step 4 built, and it demonstrates the module boundary
> in process, through a service contract and a module event. The owner answered both questions about
> earlier steps in its spec §8: step 5 stays and is renamed to service-to-service messaging, and
> step 8 is closed as superseded.

> **Tenancy left this roadmap on 2026-11-27.** Step 2 originally built multi-tenancy in full, and
> that work is complete on the branch `feature/tenant-aware-persistence`. It was taken out of the
> skeleton because tenancy reaches a service as a package rather than as copied scaffolding, and
> because the tenant registry belongs to whatever provisions tenants, not to a service that reads
> it — [ADR-0011](./adr/0011-tenancy-is-not-part-of-the-skeleton.md). Step 2 is now the part of
> that work every project needs regardless of its isolation model. A multi-tenancy package, built
> from that branch, is a separate piece of work and not a step of this skeleton.


> **Renumbered on 2026-11-27, and the module generator moved ahead of Orders.** The original edge
> ran the other way — the template had to mirror a real module. It is honoured in substance
> instead of in order: the generator produces the Orders module itself, so the template is still
> validated against a real module rather than a guess. The generator also narrowed to the module
> template, and the use-case template became a step of its own. Because the generator changes the
> host and the shared kernel's module contract it is not parallel-safe and takes a wave alone.
>
> Step numbers follow execution order, so they were reassigned rather than left as they were:
> the module generator 8 → 3, Orders 3 → 4, the asynchronous boundary 4 → 5, the use-case template
> 9 → 7, Inventory 5 → 8, and the toolkit build 7 → 9. The toolkit recon stays 6. Documents
> written before this date may cite the old numbers.
> See [`docs/features/module-generator/spec.md`](./features/module-generator/spec.md) §1.

Architecture tests are not a step. The harness ships in step 1, and every later step adds the
rules its own code makes testable.

## Not yet specified

| Area | What we'd have to learn | Blocks | How it gets sharpened |
|---|---|:---:|---|
| Cross-cutting toolkit | Which of audit logging, correlation, telemetry, background jobs, distributed locking, export, the settings store, blob storage and health checks the skeleton ships, and what each should demonstrate in a skeleton that has no product domain. The features can be listed; what any of them should *show* cannot be stated yet. The tenant-scoped key helper that ADR-0003 once made mandatory here left with tenancy on 2026-11-27 and belongs to the multi-tenancy package instead. | 9 | Step 6 — a recon pass judging each feature against the first example module |

## Out of scope

- Contracts project and typed REST client example — a cross-service publishing pattern, not a modular-monolith one; dropped by the owner during this pass.
- Vendor platform integration of any kind — gateway registration, identity messaging, internal service clients, private package feeds.
- Reproducing any particular authorization library's semantics — the skeleton ships a plain claims-and-policy layer.
- Any company-identifying information in this repository — names, product names, package prefixes, internal paths, internal table names.
- Product-domain modules — the example modules exist to demonstrate the pattern, not to be useful.

## Open decisions

None.

Resolved — kept here as history, not as open work:

- **D5: where is the stock invariant enforced?** Nowhere. The question fell away on 2026-12-22, when
  step 8 was closed. No example module holds stock.
- **Do two contexts' migration locks deadlock against one database?** No. Measured concurrent and
  sequential application on EF Core 11; both correct, no deadlock → [ADR-0004](./adr/0004-module-owned-migrations.md).
- **Does a distinct history table name per module avoid a provider collision?** The collision does
  not reproduce on these versions, so the convention was dropped in favour of EF Core's default
  name scoped to each module's schema → [ADR-0004](./adr/0004-module-owned-migrations.md).
- **What happens when the migration pass fails partway through?** It stops if the first target
  fails and continues if a later one does, exiting non-zero either way
  → [ADR-0006](./adr/0006-migration-failure-policy.md). Decided when a target meant a tenant
  database; it now means a module's context, and the policy is unchanged.
- **Which domains do the example modules model?** Catalog and Orders, decided on 2026-12-22. The
  first answer was Orders and Inventory, with stock projected from order events. The owner rejected
  it, because it needs events in both directions and is harder to read.

## Decisions so far

- Cross-cutting capabilities are rebuilt on open source behind stable interfaces → [`docs/idea-brief.md`](./idea-brief.md)
- Tenancy is not part of the skeleton; the database-per-tenant decision that preceded it was reversed → [`docs/adr/0011-tenancy-is-not-part-of-the-skeleton.md`](./adr/0011-tenancy-is-not-part-of-the-skeleton.md)
- One schema per module plus a `core` schema; no cross-module table mapping, no cross-schema foreign keys → [`docs/idea-brief.md`](./idea-brief.md)
- Each module owns its migrations; the runner lives in the API host as a start mode → [`docs/idea-brief.md`](./idea-brief.md)
- Two example modules with one real boundary between them → [`docs/idea-brief.md`](./idea-brief.md)
- Target framework `net11.0`, accepted knowing it shares an end-of-support date with the current long-term release → [`docs/idea-brief.md`](./idea-brief.md)
- Migrations-history tables use EF Core's default name, scoped per module schema → [`docs/adr/0004-module-owned-migrations.md`](./adr/0004-module-owned-migrations.md)
- The migration pass stops if the first target fails and continues past a later one, exiting non-zero either way → [`docs/adr/0006-migration-failure-policy.md`](./adr/0006-migration-failure-policy.md)
- A module is a type implementing an instance `IModule`, normally deriving from `ModuleBase`, rather than a static registration call → [`module-generator/adr/0001`](./features/module-generator/adr/0001-instance-module-contract-with-a-base-class.md)
- The host discovers modules from its dependency manifest, so declaring the dependency is the only edit and no list is kept by hand → [`module-generator/adr/0002`](./features/module-generator/adr/0002-discover-modules-from-the-dependency-manifest.md)
- A module's schema and its migration order are derived from its name, so neither is written into a shared file → [`module-generator/adr/0003`](./features/module-generator/adr/0003-derive-the-schema-and-migration-order-from-the-name.md)
- One boundary suite scans every module present, rather than tests generated into each module → [`module-generator/adr/0004`](./features/module-generator/adr/0004-one-boundary-suite-scanning-every-module.md)
- A host that discovers no module refuses to serve; the migration pass is exempt → [`module-generator/adr/0005`](./features/module-generator/adr/0005-refuse-to-serve-without-a-module.md)
- The generator runs on Linux, macOS and Windows — the last through Git Bash or WSL; the verification scripts beside it need a POSIX environment → [`module-generator/spec.md`](./features/module-generator/spec.md) §6
- Two modules of one process talk through a service contract or an in-memory module event; integration events are for service-to-service messaging only → [`example-modules-catalog-orders/adr/0001`](./features/example-modules-catalog-orders/adr/0001-return-a-verdict-per-product-from-one-batch-service-contract-call.md), [`0002`](./features/example-modules-catalog-orders/adr/0002-deliver-module-events-through-an-in-memory-channel-and-a-hosted-reader.md)
- Contract dependencies between modules form no cycle → [`example-modules-catalog-orders/adr/0013`](./features/example-modules-catalog-orders/adr/0013-forbid-cycles-among-module-contract-dependencies.md)
- The automated build skips a job only when the change provably cannot reach it, and one always-running `ci-ok` job is the single required check → `.github/scripts/classify-changes.sh`

## Dependency graph

```mermaid
flowchart LR
  s1["1 · Bootable skeleton"] -->|nothing to host the persistence foundation in| s2["2 · Per-module persistence"]
  s2 -->|the template encodes the module contract and the persistence registration| s3["3 · Module generator"]
  s3 -->|the generator produces the Orders module rather than copying a hand-written one| s4["4 · Orders, write side"]
  s3 -->|a use case is generated into a module the generator made| s7["7 · Use-case template"]
  s4 -->|the outbox needs an aggregate that emits domain events| s5["5 · Service-to-service messaging"]
  s4 -->|the recon judges each feature against a real module| s6["6 · Toolkit recon"]
  s6 -->|the build cannot start until the feature set is named| s9["9 · Toolkit build"]
  s4 -->|the rework replaces the example step 4 built| s10["10 · Example modules reworked"]
  s3 -->|the generator's sample changes with the example| s10
```

## Execution path

| Wave | Steps | Zone per step (why parallel-safe) | Unlocks |
|:---:|---|---|---|
| 1 | 1 | repo root `(new)` | 2 |
| 2 | 2 | `src/SharedKernel` + `src/Host` `(new)` | 3 |
| 3 | 3 | `.template/`, `src/Host`, `src/SharedKernel` module contract, `tests/` — **not disjoint**, runs alone | 4, 7 |
| 4 | 4 | `src/Modules/Orders`, produced by the generator, **plus** `src/SharedKernel` for the domain-event dispatcher — runs alone | 5, 6, 10 |
| 5 | 10 | `src/Modules/Orders`, `src/Modules/Catalog` `(new)`, `src/SharedKernel`, `.template/`, `shared/`, the rule files and `tests/` — **not disjoint with anything**, runs alone | — |
| 6 | 5 ∥ 6 ∥ 7 | 5: `src/SharedKernel` messaging `(new)` · 6: `docs/` `(new)` · 7: templates folder (disjoint) | 9 |

Step 9 holds no wave: it has no size and no shape until step 6 sharpens it.

## Shipped

| Step | Shipped | Link |
|---|---|---|
| 1 | 2026-11-27 | `4acf68f` scaffold: materialize skeleton |
| 2 | 2026-11-27 | `db74c53` take tenancy out of the skeleton — the step as it now stands |
| 3 | 2026-11-28 | `4d56024` merge [pull request #1](https://github.com/e-potashkin/Modular-Monolith/pull/1) — the module generator, and the Orders module it produced |
| 4 | 2026-11-30 | `20aeca2` merge [pull request #3](https://github.com/e-potashkin/Modular-Monolith/pull/3) — the Orders module, write side |
| 10 | 2026-12-22 | [changelog](./features/example-modules-catalog-orders/CHANGELOG.md) — the Catalog and Orders example modules |
