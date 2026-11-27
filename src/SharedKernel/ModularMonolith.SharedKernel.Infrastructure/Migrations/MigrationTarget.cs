using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.SharedKernel.Infrastructure.Migrations;

/// <summary>
/// One context the migration runner must apply, and where it belongs. Modules add themselves by
/// registering a target, so the runner never needs to know which modules exist.
/// </summary>
/// <param name="Name">The target's name, used in logs — a module name, or "core".</param>
/// <param name="Order">Ascending; the core schema uses 0 so it is applied before any module.</param>
/// <param name="MigrateAsync">Applies the target's migrations to the service's database.</param>
public sealed record MigrationTarget(
    string Name,
    int Order,
    Func<IServiceProvider, CancellationToken, Task> MigrateAsync);
