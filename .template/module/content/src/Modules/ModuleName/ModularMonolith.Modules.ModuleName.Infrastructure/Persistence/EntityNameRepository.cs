// SAMPLE: delete this file when you build your own module.
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using Aggregate = global::ModularMonolith.Modules.ModuleName.Domain.EntityName;

namespace ModularMonolith.Modules.ModuleName.Infrastructure;

/// <summary>Stores the example aggregate through the module's context.</summary>
/// <param name="context">The module's context.</param>
public sealed class EntityNameRepository(ModuleNameDbContext context) : Repository<Aggregate>(context);
