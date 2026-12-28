---
paths:
  - "**/*.cs"
---

# C# conventions

## Guardrails

**Never:**
- Register the mediator in a module. It is registered once at host level, with its pipeline behaviours.
- Put a business rule in a query's validator. A query takes a validator only for the shape of its input.
- Reference another module's `Domain`, `Application`, `Infrastructure` or `Api`. Only its `Contracts`.
- Re-register shared infrastructure in a module — persistence, caching, messaging, the mediator.
- Map a status code inside a module. `ApiController` turns an `Error` into a response in one place.
- Throw for an expected failure. Handlers return `ErrorOr<T>`.
- Use a database-generated identifier. IDs are GUID version 7 from `Guid.CreateVersion7()`, assigned in the application.
- Put a ticket number in a code comment. A comment describes behaviour; history belongs in the commit.
- Add `[AllowAnonymous]`, or a controller on bare `ControllerBase`, without a deliberate decision — see `security.md`.

**Always:**
- Return `ErrorOr<T>` from a handler.
- Use a record with positional syntax for a command, a query or a DTO, and `<param>` XML docs on its parameters.
- Omit `()` on a parameterless record: `public sealed record GetPingQuery : IQuery<Pong>;`
- Use named arguments when constructing a DTO with more than one parameter of the same type.
- Include a `CancellationToken` in every async method and pass it on.
- Keep the build clean: `TreatWarningsAsErrors` is on, so every warning is an error.
- Use the `[LoggerMessage]` source generator for logs on a per-request or per-event path. Put the
  messages in a sibling file `<TypeName>.LogMessages.cs` holding `internal static partial class
  <TypeName>LogMessages`, **not** in a partial of the consumer: the consumer is often an open
  generic, and the generator then duplicates the generated code per closed type. A shared
  `<Area>LogMessages` is only for messages several types in the same layer use.

## Code style

- **StyleCop** is enforced at build time through `StyleCop.ruleset` at the repository root; `.editorconfig` drives the IDE. Severities live in the ruleset — change them there, not with a scattered `#pragma`.
- A scoped suppression needs a comment saying why. There are three in the shared kernel for `SA1649`, where a file deliberately groups a few small related contracts.
- Nullable reference types are on.
- An extension method is a **C# 14 extension block**: `extension(IServiceCollection services) { … }`,
  with the members inside. Do not add a `this`-parameter method. The receiver is not a parameter,
  so it gets no `<param>` tag — leaving one is a dangling doc reference and the build fails on it.
- NuGet versions are centrally managed in `Directory.Packages.props`; a `PackageReference` carries no `Version`.
- File naming: `*Command.cs`, `*Query.cs`, `*Request.cs`, `*Response.cs`, one public type per file.
- Wire DTOs live in `Requests/` and `Responses/` folders under `shared/ModularMonolith.Contracts/<Module>/`.
- Namespaces follow the project name and folder path. No manual `RootNamespace`.
- `dotnet format --verify-no-changes` is what CI checks. Run it before you push.

## Where a file goes

A module's layers are grouped the same way in every module, so a reader who learns one finds the
next without looking. The folder path is the namespace: a use case in `Commands/<UseCase>/` is in
`…Application.Commands.<UseCase>`.

```
<Module>.Domain/
  Entities/        the aggregate, its children, its enums
  ValueObjects/    the values that carry a rule of their own
  Events/          the domain events it raises
  Errors/          the module's error catalog, one static class
<Module>.Application/
  Commands/<UseCase>/   the command, its handler, its validator, and the domain-event handler that
                        finishes the use case
  Queries/<UseCase>/    the query, its handler, its validator, the DTOs that query returns
  Common/               what more than one use case shares, and the module's `IUnitOfWork`
  Services/             what implements the module's `Contracts` interfaces
  Events/               the handlers of other modules' module events
<Module>.Infrastructure/
  Persistence/     the context, its configurations, its migrations
<Module>.Api/
  Controllers/V1/  one folder per API version
```

- **One folder per use case**, named for the use case and not for the entity — the verb and what it
  acts on, as the command or query is named. Everything that use case needs sits in it, so a slice
  is deleted by deleting a folder.
- **The error catalog is Domain, not Application.** The codes name business outcomes, and the
  aggregate's own transition methods are what produce most of them. A handler returns a catalog value rather
  than building an `Error` at the call site, so one code never carries two descriptions.
  **An error whose description must name the offending value is a method of the catalog.**
  `ValidationBehavior` rebuilds a validator failure as `Error.Validation(propertyName, message)` and
  keeps no metadata, so the description is the only channel that reaches the caller.
  `OrderErrors.ProductRepeated` is the worked example: `Order.Place` returns it, and
  `PlaceOrderCommandValidator` uses its description.
- **A query returns its own DTOs**, declared beside it. Never the wire contract's types: those live
  in `shared/ModularMonolith.Contracts/<Module>/` and the presentation layer maps to them.
- **Add a folder when it holds something**, not in advance. A module grows `Services/`,
  `Repositories/` or `Consumers/` when it has one, and not before.
- **A module's repository is the shared `Repository<T>`.** Register it directly; a named subclass
  that adds no method is a type with nothing to say. Derive only to add one.

## Key types

| Type | Base | Purpose |
|---|---|---|
| Command | `ICommand` / `ICommand<T>` | Write operations; validator where the shape needs one |
| Query | `IQuery<T>` | Read operations; validator only for the shape of the input |
| Handler | `ICommandHandler<…>` / `IQueryHandler<…>` | Returns `ErrorOr<T>` |
| Controller | `ApiController` | Carries `[Authorize]`; maps no status code itself |
| Entity | `Entity` / `AggregateRoot` | GUID v7 identity, private setters, domain events |
| Value object | `sealed record` | Private constructor, get-only properties, one `Create` returning `ErrorOr<T>` |
| Module | `ModuleBase` + `[Module("Name")]` | Declares only what differs from the default |

## Module shape

A module is one folder with five projects and its own `tests/` folder. `ModuleBase` supplies the name, the schema (the name lower-cased), the presentation assembly and the migration order, so a module declares only its registrations. The host discovers it from the dependency manifest; nothing is added to a hand-maintained list.

Generate one rather than copying by hand:

```bash
.template/module/create-module.sh <Name> [--entity <EntityName>]
```
