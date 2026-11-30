// SAMPLE: delete this file when you build your own module.
using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;
using ModularMonolith.Modules.ModuleName.Infrastructure;
using ModularMonolith.Modules.ModuleName.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using Aggregate = global::ModularMonolith.Modules.ModuleName.Domain.Entities.EntityName;

namespace ModularMonolith.Modules.ModuleName.IntegrationTests;

/// <summary>
/// The example operation against a real server, on the module's own schema. The assertions read
/// the row back from the database: a mapping error or a constraint violation surfaces here and
/// nowhere else. The schema comes from the module's migrations once it has any, and from the
/// model until then.
/// </summary>
// One container and one schema are shared, and each test empties that schema before it runs, so
// two tests in flight would truncate each other's rows. TUnit runs tests in parallel by default.
[NotInParallel(nameof(ModuleNameDatabase))]
public sealed class PlaceEntityNamePersistenceTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await ModuleNameDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task Placing_stores_the_aggregate_in_the_modules_own_schema(CancellationToken cancellationToken)
    {
        ModuleNameDatabase.SkipIfUnavailable();

        await using var context = ModuleNameDatabase.NewContext();
        var handler = new PlaceEntityNameCommandHandler(
            new Repository<Aggregate>(context),
            context,
            new DomainEventDispatchResult());
        var placedOn = DateTimeOffset.UtcNow;

        var result = await handler.Handle(new PlaceEntityNameCommand("reference-1", placedOn), cancellationToken);

        await using var reading = ModuleNameDatabase.NewContext();
        var stored = await reading.Set<Aggregate>().SingleAsync();

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(stored.Id).IsEqualTo(result.Value);
        await Assert.That(stored.Reference).IsEqualTo("reference-1");
        await Assert.That(stored.PlacedOn.ToUnixTimeMilliseconds()).IsEqualTo(placedOn.ToUnixTimeMilliseconds());
    }

    [Test]
    public async Task The_modules_migrations_created_its_schema_and_its_own_history_table(CancellationToken cancellationToken)
    {
        ModuleNameDatabase.SkipIfUnavailable();

        await using var context = ModuleNameDatabase.NewContext();

        // A generated module has no migration yet, so there is no history table to find. This
        // test starts proving ADR-0004 the moment the author creates their first one — it is
        // skipped rather than deleted, so the rule is waiting for the schema rather than absent.
        if (!context.Database.GetMigrations().Any())
        {
            Skip.Test(
                "This module has no migration yet. Create its first one and this test proves the "
                + "history table lands in the module's own schema.");
        }

        var applied = await context.Database.GetAppliedMigrationsAsync(cancellationToken);
        var historySchema = await context.Database
            .SqlQuery<string>($"""
                SELECT table_schema AS "Value" FROM information_schema.tables
                WHERE table_name = '__EFMigrationsHistory'
                """)
            .ToListAsync(cancellationToken);

        await Assert.That(applied).IsNotEmpty();
        await Assert.That(historySchema).Contains(ModuleNameDbContext.SchemaName);
    }

    [Test]
    public async Task A_reference_longer_than_the_column_is_refused_by_the_database(CancellationToken cancellationToken)
    {
        ModuleNameDatabase.SkipIfUnavailable();

        await using var context = ModuleNameDatabase.NewContext();
        context.Set<Aggregate>().Add(Aggregate.Place(new string('x', 65), DateTimeOffset.UtcNow));

        await Assert.That(async () => await context.SaveChangesAsync(cancellationToken))
            .Throws<DbUpdateException>();
    }
}
