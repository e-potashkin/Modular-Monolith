using Microsoft.Extensions.Logging;
using ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// What reaches the log. These never assert on message text, which is a diagnostic and not a
/// contract: they assert on level, category, structured values, and on what must be absent.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class PlaceOrderLoggingTests
{
    private const string SensitiveReference = "CALLER-REF-SENSITIVE-0001";

    private static readonly OrderLine First = new(Guid.Parse("33333333-cccc-4ccc-8ccc-000000000001"), 8731);
    private static readonly OrderLine Second = new(Guid.Parse("33333333-cccc-4ccc-8ccc-000000000002"), 4219);

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task A_refusal_writes_one_warning_carrying_the_code_and_the_order_identifier(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var first = await harness.PlaceAsync(SensitiveReference, [First, Second], cancellationToken);

        await harness.PlaceAsync(SensitiveReference, [First], cancellationToken);

        var warnings = harness.Logs.Entries
            .Where(entry => entry.Level == LogLevel.Warning && entry.Category.Contains("PlaceOrderCommandHandler", StringComparison.Ordinal))
            .ToList();
        await Assert.That(warnings.Count).IsEqualTo(1);
        await Assert.That(warnings[0].Everything).Contains("Orders.ReferenceAlreadyUsed");
        await Assert.That(warnings[0].Everything).Contains(first.Value.ToString());
    }

    [Test]
    public async Task No_log_entry_carries_the_caller_reference_or_the_line_contents(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        // Every path the handler has: a placement, a matching retry, a refusal, and a follow-up failure.
        await harness.PlaceAsync(SensitiveReference, [First, Second], cancellationToken);
        await harness.PlaceAsync(SensitiveReference, [Second, First], cancellationToken);
        await harness.PlaceAsync(SensitiveReference, [First], cancellationToken);
        harness.Probe.Failing = true;
        await harness.PlaceAsync("CALLER-REF-SENSITIVE-0002", [First, Second], cancellationToken);
        await harness.PlaceAsync("CALLER-REF-SENSITIVE-0002", [First, Second], cancellationToken);

        string[] sensitive =
        [
            "CALLER-REF-SENSITIVE",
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
