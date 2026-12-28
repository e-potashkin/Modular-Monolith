using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;
using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// What reaches the log. These never assert on message text, which is a diagnostic and not a
/// contract: they assert on level, category, structured values, and on what must be absent.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class PlaceOrderLoggingTests
{
    private static readonly OrderLine First = OrderLine.Create(Guid.Parse("33333333-cccc-4ccc-8ccc-000000000001"), Quantity.Create(8731).Value, FakeProductAvailabilityService.Price).Value;
    private static readonly OrderLine Second = OrderLine.Create(Guid.Parse("33333333-cccc-4ccc-8ccc-000000000002"), Quantity.Create(4219).Value, FakeProductAvailabilityService.Price).Value;

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task No_log_entry_carries_the_line_contents(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        // Every path the handler has: a placement, a refusal, and a failing event handler.
        await harness.PlaceAsync([First, Second], cancellationToken);
        await harness.PlaceAsync([First, First], cancellationToken);
        harness.Probe.Failing = true;
        await Assert.That(async () => await harness.PlaceAsync(
            [First, Second], cancellationToken)).Throws<DomainEventDispatchException>();

        string[] sensitive =
        [
            First.ProductId.ToString(),
            Second.ProductId.ToString(),
        ];

        await Assert.That(harness.Logs.Entries.Count).IsGreaterThan(0);
        foreach (var entry in harness.Logs.Entries)
        {
            foreach (var value in sensitive)
            {
                await Assert.That(entry.Everything.Contains(value, StringComparison.OrdinalIgnoreCase)).IsFalse();
            }
        }
    }
}
