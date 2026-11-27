---
status: Draft
owner: "Eugene Potashkin"
updated_at: "2026-11-27"
depth: "medium"
---

# Idea brief — modular-monolith-skeleton

## 1. Raw idea

> Build a skeleton project with Modular Monolith architecture. Take an existing reference
> implementation, clean out all vendor and product NuGet packages and their custom implementations,
> and drop all product modules. The result should be a clean Modular Monolith project that can be
> reused for new projects, plus example modules that show most of the features in the SharedKernel.
> Research existing patterns and implementations. Check the migrations part: in the new skeleton,
> each module should own its migrations, not a separate project. Target .NET 11.

> **Redaction note.** The owner's original words named a specific employer, its NuGet package
> prefixes, a product name and a local filesystem path. Those identifiers are removed here by the
> owner's standing instruction that this repository contain no company information. Nothing else
> about the request was changed.

## 2. Problem

Starting a new .NET service means copying an existing one and deleting whatever does not apply.
That source mixes three separable things: a reusable Modular Monolith skeleton, platform
integration with a specific vendor's libraries, and product-domain modules. Nothing marks the
boundaries between them, so every new project repeats the same deletion work and silently inherits
whatever was missed. **Owner-reported.**

A second, narrower problem is migration ownership. In the reference implementation every migration
lives in one central migrations project, behind a single aggregating `DbContext` and a single
migrations-history table. That project references every module's Domain and Infrastructure
assemblies, so no module is self-contained, and two engineers working on different modules still
collide in one migrations folder. **Owner-reported**, confirmed by inspecting the reference
implementation.

Desired observable outcome: a repository that builds and whose tests pass with no vendor package
references at all, where adding a module means adding one folder that carries its own migrations,
and where example modules exercise the SharedKernel's features in a way a newcomer can read.

## 3. Users

- **Engineers starting a new service.** They clone the skeleton and add product modules.
  **Owner-reported.**
- **Engineers adding a module to a service already built from the skeleton.** The module folder and
  its migrations should be the only things they touch.
- **Operators deploying the service.** With database-per-tenant they run the migration step across
  every tenant database before traffic is served. **Assumption**, derived from the tenancy model
  the owner chose.

## 4. Why now

**No hard deadline established.** The owner gave no delivery date and named no blocked project. One
dated fact sits near the request: .NET 11 reached general availability on 2026-11-10
(**source-verified**, dotnet.microsoft.com, read 2026-11-27). Treating that as urgency would be an
inference the owner did not make.

## 5. Out of scope

Agreed exclusions (**owner-required**):

- **All product modules** from the reference implementation. They carry domain logic no new project
  wants.
- **All vendor package references** and the SharedKernel code that exists only to adapt them.
- **The central migrations project.** Migrations move into each module; the aggregating `DbContext`
  disappears.
- **Vendor platform integration** — gateway registration, identity messaging contracts, internal
  service REST clients, private package feeds.
- **Reproducing the vendor authorization library's semantics.** The skeleton ships a plain
  claims-and-policy layer instead.
- **Any company-identifying information in this repository** — names, product names, package
  prefixes, internal paths, internal table names. Standing owner instruction, 2026-11-27.

Confirmed constraints to preserve (**owner-accepted**, decided during the interview):

- **Layering stays:** per module `Api / Application / Domain / Infrastructure / Contracts`, plus the
  five SharedKernel projects (`Api`, `Application`, `Domain`, `Infrastructure`, `TestUtilities`).
- **Database per tenant:** a tenant registry, per-request connection resolution, and a migration
  pass over every tenant database.
- **Schema per module**, plus a `core` schema for platform tables. Each module owns its migrations
  and its own migrations-history table. No module maps another module's tables, and there are no
  cross-schema foreign keys.
- **The migration runner lives inside the API host** as a start mode, not in a separate project.
- **All five external systems stay wired and tested:** PostgreSQL, RabbitMQ, Redis, MongoDB and blob
  storage (an emulator in tests).
- ~~One slim contracts project plus a typed REST client example.~~ **Superseded during the roadmap
  pass:** the owner dropped it. It is a cross-service publishing pattern, not a modular-monolith
  one, and it was the only step that did not serve the destination.
- **The `dotnet new` templates stay and are extended.** The reference implementation already ships
  templates for a module and for a use case, plus code snippets. The owner stated these need updates
  and improvements rather than replacement.
- **Target framework `net11.0`**, chosen with the support-window tradeoff on the table.
- **Repository conventions stay:** an `.slnx` solution, central package management, shared build
  properties, `.editorconfig`, static analysis, architecture tests, container-backed integration
  tests, and a `docker-compose` file for local infrastructure.

## 6. Risks

Weakest consequential assumption first.

1. **The open-source rebuild of multitenancy and authorization may not line up with the vendor's
   model.** The skeleton implements the tenant context, the tenant registry and policy evaluation
   from scratch. A project that later swaps the vendor libraries back in may find the seams do not
   match and rewrite the persistence wiring anyway. **Assumption** — nobody has attempted the swap.
   *Reversibility:* low once modules are built on the open-source shape. *Ownership:* unassigned.
2. **Per-module migrations combined with database-per-tenant have no transaction across modules.** A
   run over N tenants × M modules can fail partway, leaving a tenant migrated for some modules and
   not others. The skeleton must define the ordering (core schema first) and the failure policy, or
   it teaches a pattern that breaks on the first partial failure. **Assumption.**
3. **Schema-per-module removes database-enforced referential integrity between modules.** Accepted
   deliberately as the price of module independence. The consequence is that orphaned references
   become an application concern needing a documented convention.
4. **`net11.0` buys no extra support lifetime.** .NET 11 is STS, end of support 2028-11-14; .NET 10
   is LTS, end of support 2028-11-14 — the same date (**source-verified**, dotnet.microsoft.com and
   the dotnet/core releases page, read 2026-11-27). Only the .NET 10 SDK is installed on the
   development machine (**source-verified**, `dotnet --list-sdks`, 2026-11-27). The owner accepted
   `net11.0` with these facts stated.
5. **Keeping all five external systems makes the test suite slow.** Five containers per integration
   run. **Owner-accepted** — the owner chose full parity over a faster default. *Consequence:*
   engineers may stop running integration tests locally.
6. **The build is large.** The SharedKernel's application layer alone holds roughly ninety source
   files in the reference implementation, and its vendor-backed infrastructure must be replaced
   rather than deleted. This is a multi-week effort.
7. **Two example modules are code to maintain.** Every SharedKernel change ripples into both
   examples and their tests. **Owner-accepted** as the price of demonstrating a real module boundary.

### Evidence ledger

| Claim / question | Class | Source / origin | Finding / limit |
|---|---|---|---|
| The reference implementation mixes skeleton, vendor integration and product modules | owner-reported | owner, 2026-11-27 | Confirmed by inspection; the source itself is not quoted here |
| All its migrations sit in one project behind one `DbContext` | owner-reported | inspection of the reference implementation, 2026-11-27 | Roughly ninety migrations, one history table |
| Its modules already own `DbContext` types but not migrations | owner-reported | same inspection | This is why per-module migrations are feasible at all |
| A shared entity is mapped by both the SharedKernel and a module | owner-reported | same inspection | This is why table ownership had to be decided |
| The reference implementation uses database-per-tenant | owner-reported | same inspection | Includes per-tenant server routing |
| It already ships `dotnet new` templates for a module and a use case | owner-reported | same inspection | The module template has no migrations folder — a gap to close |
| .NET 11 GA 2026-11-10, STS, end of support 2028-11-14 | source-verified | dotnet.microsoft.com/download/dotnet; the dotnet/core releases page — fetched 2026-11-27 | Runtime version 11.0.0; no SDK version published on those pages |
| .NET 10 is LTS, end of support 2028-11-14 | source-verified | same pages, same date | Identical end-of-support date to .NET 11 |
| Only the .NET 10 SDK is installed locally | source-verified | `dotnet --list-sdks`, 2026-11-27 | The .NET 11 SDK must be installed before the migration |

**Research limits.** The .NET release facts were fetched by a read-only helper from two primary
pages and the quotes were inspected. No independent critique agent was dispatched: the consequential
choices were put to the owner directly, with their tradeoffs stated at the point of decision. The
owner's agreement to a recommendation is recorded as a decision, not as independent evidence for its
premises. Claims about the reference implementation are recorded as owner-reported, because the
supporting material is not citable in this repository.

## 7. Recommendation

**Direction.** Build a Modular Monolith skeleton that keeps the reference implementation's structure
and conventions, replaces every vendor-backed SharedKernel capability with a working open-source
implementation behind the same interfaces, and ships two example modules that exercise the
SharedKernel across a real module boundary. Migrations move out of the central project: each module
owns its schema, its migrations folder and its history table, and a `migrate` start mode on the API
host applies them across every tenant database, core schema first.

**Observable intended result.** The repository builds and its tests pass with no vendor package
references anywhere in the solution. Adding a module means adding one folder whose migrations travel
with it. Bringing up local infrastructure and running the integration suite proves the module
boundary, the outbox, and tenant isolation across at least two tenant databases.

**Owner-accepted decisions** (all taken during the interview):

| Decision | Choice |
|---|---|
| Vendor capabilities | Rebuild on open-source behind the existing SharedKernel interfaces |
| Tenancy model | Database per tenant |
| Table ownership | Schema per module, plus a `core` schema for platform tables |
| Migration runner | Inside the API host, as a start mode — no separate project |
| Example modules | Two, plus one real boundary between them |
| Target framework | `net11.0` |
| External systems | Keep all five |
| Contracts packages | ~~Keep one slim example~~ — dropped during the roadmap pass as out of scope |
| Tenancy implementation | Hand-rolled, not a third-party multitenancy library |
| Project generation | Extend the existing `dotnet new` templates rather than replace them |
| Repository content | No company-identifying information, ever |

**Major tradeoff.** Full parity with the reference implementation's shape — database per tenant,
five external systems, two example modules — buys a skeleton a real project can adopt almost
unchanged. It costs build size, test-suite speed, and ongoing maintenance of example code. The owner
chose parity at every point where parity and simplicity conflicted.

**Decisions added during the roadmap pass.** Two choices were made after this brief was first
written, and they supersede the text above where they conflict.

1. **Tenancy is hand-rolled.** The leading open-source multitenancy library for .NET targets
   `net11.0` and would supply tenant resolution and per-tenant connection strings off the shelf,
   but its published packages now require accepting a maintenance-fee licence for
   revenue-generating use. A skeleton that depends on it passes that obligation to every project
   generated from it. Since no library solves the migrate-every-tenant loop anyway — that is
   hand-rolled in every implementation found — the library would have covered only the easy half.
   **Owner-accepted.** *Risk:* tenant resolution has edge cases a mature library already handles,
   notably resolution during remote authentication callbacks and tenant switching invalidating a
   cached scoped context.
2. **The contracts and typed-client example is dropped.** See §5.

**Credible alternatives rejected.** A single kitchen-sink example module (rejected: cannot
demonstrate a boundary). Row-level tenancy with query filters (rejected: leaks through the raw-SQL
and query-builder paths that the stack also uses). A single-database skeleton with in-process events
(rejected: real services use a broker). Staying on `net10.0` LTS (rejected by the owner after the
identical-support-date fact was stated).

**Outcome: ready-for-specify.**

Every consequential choice is confirmed by the owner and no blocking unknown remains. The open
questions in §8 are non-blocking and belong to the specification and design stages.

Next action: `/sdd:specify modular-monolith-skeleton`.

## 8. Open questions

| # | Unknown | Consequence | Blocking? | Verification action | Owner |
|---|---|---|---|---|---|
| 1 | What is the failure policy when a migration run fails partway through tenants × modules? | A partial run leaves tenants inconsistent across modules; the skeleton would teach a pattern that breaks on first failure | Non-blocking — a design decision for the next stage | Decide during design: fail closed and stop, or continue and report per tenant | unassigned |
| 2 | Which concrete domains do the two example modules model? | Affects readability and how obvious the boundary is; a badly chosen pair makes the integration event look artificial | Non-blocking | Pick during specification — `Orders` and `Catalog` is the working proposal, not an accepted decision | unassigned |
| 3 | Should the open-source authorization layer mirror a particular policy shape? | If a project must later swap in a different authorization library, a mismatched shape forces a rewrite of every module's authorization attributes | Non-blocking | Decide during design, once the module authorization surface is drawn | unassigned |
| 4 | Do the architecture tests need to enforce the no-cross-schema rule, or is convention enough? | Without an automated check, the module boundary erodes quietly as the codebase grows | Resolved during the roadmap pass — the rules are enforced, and each step adds the rules it makes testable | — | — |
| 5 | Does a distinct migrations-history table name per module suffice, or do two contexts in one database collide? | A reported provider issue makes the history-table existence check match the table in any schema, so one module could believe its migrations are already applied | Non-blocking, but it must be settled before the migration pipeline is built | Prototype two contexts against one database and observe | unassigned |
| 6 | Do two contexts' database-wide migration locks serialise or deadlock in one database? | The migration runner applies several modules to the same tenant database in sequence; a deadlock there stops every tenant | Non-blocking, settle before the migration pipeline is built | Prototype; no documentation covers it | unassigned |
