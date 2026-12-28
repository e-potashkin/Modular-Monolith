// SAMPLE: delete this file when you build your own module.
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;
using ModularMonolith.Modules.ModuleName.Domain.Entities;
using ModularMonolith.Modules.ModuleName.Infrastructure;
using ModularMonolith.Modules.ModuleName.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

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
            new Repository<EntityName>(context),
            context,
            TimeProvider.System);
        var before = DateTimeOffset.UtcNow;

        var result = await handler.Handle(new PlaceEntityNameCommand("item-1"), cancellationToken);

        await using var reading = ModuleNameDatabase.NewContext();
        var stored = await reading.Set<EntityName>().SingleAsync();

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(stored.Id).IsEqualTo(result.Value);
        await Assert.That(stored.Name.Value).IsEqualTo("item-1");
        await Assert.That(stored.PlacedOn.ToUnixTimeMilliseconds())
            .IsBetween(before.ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    [Test]
    public async Task The_modules_migrations_created_its_schema_and_its_own_history_table(CancellationToken cancellationToken)
    {
        ModuleNameDatabase.SkipIfUnavailable();

        await using var context = ModuleNameDatabase.NewContext();

        // A generated module has no migration yet, so there is no history table to find. This
        // test starts proving where the history table lands the moment the author creates their first one — it is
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
    public async Task A_name_longer_than_the_column_is_refused_by_the_database(CancellationToken cancellationToken)
    {
        ModuleNameDatabase.SkipIfUnavailable();

        await using var context = ModuleNameDatabase.NewContext();
        var tooLong = new string('x', 65);

        // No such name can be built in the domain, so the test writes the row past it.
        await Assert.That(async () => await context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO modulename."EntityTableName" ("Id", "Name", "PlacedOn", "IsClosed")
                VALUES ({Guid.CreateVersion7()}, {tooLong}, {DateTimeOffset.UtcNow}, FALSE)
                """,
                cancellationToken))
            .Throws<DbException>();
    }
}
