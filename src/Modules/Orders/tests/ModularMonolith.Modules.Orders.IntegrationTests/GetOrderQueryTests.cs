using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Application.Queries.GetOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Infrastructure;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using static ModularMonolith.Modules.Orders.IntegrationTests.TransitionTestKit;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// T10: reading one order back through the real pipeline and PostgreSQL. The query is judged by
/// what it leaves behind as much as by what it returns: every test that reads also proves the
/// stored state did not move.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class GetOrderQueryTests
{
    private const string CommandCategory = "Microsoft.EntityFrameworkCore.Database.Command";

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task A_recorded_order_comes_back_with_all_seven_facts(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);

        var result = await QueryAsync(harness, id, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        var order = result.Value;
        await Assert.That(order.Id).IsEqualTo(id);
        await Assert.That(order.Reference).IsEqualTo(SeedReference);
        await Assert.That(order.Status).IsEqualTo("placed");
        await Assert.That(order.PlacedOn).IsEqualTo(Earlier);
        await Assert.That(order.FollowUpPending).IsFalse();
        await Assert.That(order.Lines.Select(line => (line.ProductId, line.Quantity)).Order().ToArray())
            .IsEquivalentTo(SeedLines.Select(line => (line.ProductId, line.Quantity)).Order().ToArray());
    }

    [Test]
    [Arguments(OrderStatus.Placed, "placed")]
    [Arguments(OrderStatus.Confirmed, "confirmed")]
    [Arguments(OrderStatus.Cancelled, "cancelled")]
    public async Task The_status_is_the_lower_case_word_the_wire_contract_names(
        OrderStatus stored,
        string expected,
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var id = await SeedAsync(stored, cancellationToken);

        var result = await QueryAsync(harness, id, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(result.Value.Status).IsEqualTo(expected);
    }

    [Test]
    public async Task An_order_placed_through_the_command_is_readable_with_the_systems_moment(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var placed = await harness.PlaceAsync("read-back-ref-1", SeedLines, cancellationToken);
        await Assert.That(placed.IsError).IsFalse();

        var result = await QueryAsync(harness, placed.Value, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(result.Value.Reference).IsEqualTo("read-back-ref-1");
        await Assert.That(result.Value.PlacedOn).IsEqualTo(PlaceOrderHarness.Now);
        await Assert.That(result.Value.Lines.Count).IsEqualTo(SeedLines.Length);
    }

    [Test]
    public async Task Reading_an_order_changes_nothing_and_tracks_nothing(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);
        var before = await SnapshotAsync(cancellationToken);
        harness.Logs.Clear();

        await using var scope = harness.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetOrderQuery(id), cancellationToken);
        var tracked = scope.ServiceProvider.GetRequiredService<OrdersDbContext>().ChangeTracker.Entries().Count();

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(tracked).IsEqualTo(0);
        await Assert.That(await SnapshotAsync(cancellationToken)).IsEqualTo(before);
        await Assert.That(CommandTexts(harness).Any(IsWrite)).IsFalse();
    }

    [Test]
    public async Task An_unknown_identifier_returns_not_found_and_changes_nothing(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        await SeedAsync(OrderStatus.Placed, cancellationToken);
        var before = await SnapshotAsync(cancellationToken);

        var result = await QueryAsync(harness, Guid.CreateVersion7(), cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError).IsEqualTo(OrderErrors.OrderNotFound);
        await Assert.That(await SnapshotAsync(cancellationToken)).IsEqualTo(before);
    }

    [Test]
    public async Task The_same_query_twice_gives_an_identical_answer(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var id = await SeedAsync(OrderStatus.Confirmed, cancellationToken);

        var first = await QueryAsync(harness, id, cancellationToken);
        var second = await QueryAsync(harness, id, cancellationToken);

        await Assert.That(first.IsError).IsFalse();
        await Assert.That(second.IsError).IsFalse();
        await Assert.That(Flatten(second.Value)).IsEqualTo(Flatten(first.Value));
    }

    [Test]
    public async Task An_order_with_unfinished_follow_up_work_is_readable_and_says_so(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var order = Aggregate.Place(SeedReference, SeedLines, Earlier).Value;
        order.MarkFollowUpPending();
        await StoreAsync(order, cancellationToken);

        var result = await QueryAsync(harness, order.Id, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(result.Value.FollowUpPending).IsTrue();
    }

    [Test]
    public async Task An_order_with_a_hundred_lines_returns_all_of_them(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var lines = Enumerable.Range(1, 100).Select(n => new OrderLine(Guid.CreateVersion7(), n)).ToArray();
        var order = Aggregate.Place("hundred-lines-ref", lines, Earlier).Value;
        await StoreAsync(order, cancellationToken);

        var result = await QueryAsync(harness, order.Id, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(result.Value.Lines.Count).IsEqualTo(100);
        await Assert.That(result.Value.Lines.Select(line => (line.ProductId, line.Quantity)).Order().ToArray())
            .IsEquivalentTo(lines.Select(line => (line.ProductId, line.Quantity)).Order().ToArray());
    }

    [Test]
    public async Task The_generated_sql_selects_only_what_the_response_carries(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);
        harness.Logs.Clear();

        var result = await QueryAsync(harness, id, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        var selects = CommandTexts(harness).Where(text => text.Contains("SELECT", StringComparison.OrdinalIgnoreCase)).ToList();
        await Assert.That(selects.Count).IsGreaterThan(0);

        // The response carries seven facts. The one column the table has beyond them is the
        // concurrency token, which only a tracked write needs; reading it means an entity was
        // materialised rather than projected.
        await Assert.That(selects.Any(text => text.Contains("xmin", StringComparison.OrdinalIgnoreCase))).IsFalse();
        await Assert.That(selects.Any(text => text.Contains("SELECT *", StringComparison.OrdinalIgnoreCase))).IsFalse();

        // And every column the response does carry is read.
        var everything = string.Join('\n', selects);
        foreach (var column in new[] { "Id", "Reference", "PlacedOn", "Status", "FollowUpPending", "ProductId", "Quantity" })
        {
            await Assert.That(everything.Contains($"\"{column}\"", StringComparison.Ordinal)).IsTrue();
        }
    }

    [Test]
    public async Task The_query_has_no_validator()
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        await using var scope = harness.CreateScope();

        var validators = scope.ServiceProvider.GetServices<IValidator<GetOrderQuery>>();

        await Assert.That(validators.Count()).IsEqualTo(0);
    }

    private static async Task<ErrorOr.ErrorOr<OrderDetails>> QueryAsync(
        PlaceOrderHarness harness,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        await using var scope = harness.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetOrderQuery(orderId), cancellationToken);
    }

    private static async Task StoreAsync(Aggregate order, CancellationToken cancellationToken)
    {
        await using var writing = OrdersDatabase.NewContext();
        writing.Set<Aggregate>().Add(order);
        await writing.SaveChangesAsync(cancellationToken);
    }

    /// <summary>What the database holds, read with a context of its own: row counts, each order's concurrency token and its columns.</summary>
    private static async Task<string> SnapshotAsync(CancellationToken cancellationToken)
    {
        await using var reading = OrdersDatabase.NewContext();
        var orders = await reading.Set<Aggregate>().AsNoTracking()
            .OrderBy(order => order.Id)
            .Select(order => new
            {
                order.Id,
                order.Reference,
                order.PlacedOn,
                order.Status,
                order.FollowUpPending,
                Version = EF.Property<uint>(order, "xmin"),
                Lines = order.Lines.Count,
            })
            .ToListAsync(cancellationToken);
        return string.Join(";", orders.Select(order => string.Join(",", order.Id, order.Reference, order.PlacedOn.UtcTicks, order.Status, order.FollowUpPending, order.Version, order.Lines)));
    }

    private static string Flatten(OrderDetails order) =>
        string.Join(
            "|",
            order.Id,
            order.Reference,
            order.Status,
            order.PlacedOn.UtcTicks,
            order.FollowUpPending,
            string.Join(",", order.Lines.Select(line => $"{line.ProductId}:{line.Quantity}").Order()));

    private static List<string> CommandTexts(PlaceOrderHarness harness) =>
        harness.Logs.Entries.Where(entry => entry.Category == CommandCategory).Select(entry => entry.Everything).ToList();

    private static bool IsWrite(string text) =>
        text.Contains("INSERT INTO", StringComparison.OrdinalIgnoreCase)
        || text.Contains("UPDATE ", StringComparison.OrdinalIgnoreCase)
        || text.Contains("DELETE FROM", StringComparison.OrdinalIgnoreCase);
}
