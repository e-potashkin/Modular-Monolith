using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ModularMonolith.SharedKernel.Domain.Abstractions;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

namespace ModularMonolith.SharedKernel.Tests.Persistence;

/// <summary>A test-local aggregate, so the shared repository is exercised without any module.</summary>
public sealed class WidgetAggregate : AggregateRoot
{
    private WidgetAggregate()
    {
    }

    public static WidgetAggregate Create() => new() { };
}

/// <summary>
/// A context that never connects. Npgsql opens a connection only when a query runs, and these
/// tests inspect the query without running it.
/// </summary>
public sealed class WidgetContext()
    : DbContext(new DbContextOptionsBuilder<WidgetContext>()
        .UseNpgsql("Host=unused;Database=unused")
        .Options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<WidgetAggregate>(b =>
        {
            b.HasKey(w => w.Id);
            b.Ignore(w => w.DomainEvents);
        });
}

/// <summary>The shared repository hands out an untracked and a tracked query, and they differ.</summary>
public sealed class RepositoryQueryableTests
{
    [Test]
    public async Task GetQueryable_returns_an_untracked_query()
    {
        await using var context = new WidgetContext();
        var repository = new Repository<WidgetAggregate>(context);

        var query = repository.GetQueryable();

        await Assert.That(CallsOf(query.Expression)).Contains("AsNoTracking");
    }

    [Test]
    public async Task GetTrackingQueryable_returns_a_tracked_query()
    {
        await using var context = new WidgetContext();
        var repository = new Repository<WidgetAggregate>(context);

        var query = repository.GetTrackingQueryable();

        await Assert.That(CallsOf(query.Expression)).DoesNotContain("AsNoTracking");
        await Assert.That(context.ChangeTracker.QueryTrackingBehavior).IsEqualTo(QueryTrackingBehavior.TrackAll);
    }

    [Test]
    public async Task The_two_queryables_are_not_the_same_query()
    {
        await using var context = new WidgetContext();
        var repository = new Repository<WidgetAggregate>(context);

        var untracked = CallsOf(repository.GetQueryable().Expression);
        var tracked = CallsOf(repository.GetTrackingQueryable().Expression);

        await Assert.That(untracked).IsNotEquivalentTo(tracked);
    }

    private static List<string> CallsOf(Expression expression)
    {
        var names = new List<string>();
        for (var current = expression; current is MethodCallExpression call; current = call.Arguments[0])
        {
            names.Add(call.Method.Name);
        }

        return names;
    }
}
