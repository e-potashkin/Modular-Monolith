using ModularMonolith.SharedKernel.TestUtilities;

namespace ModularMonolith.Host.Tests;

/// <summary>The counter behind every round-trip budget. A synchronous command is a round trip too.</summary>
public sealed class RoundTripCounterTests
{
    [Test]
    public async Task Every_kind_of_command_counts_once_whether_it_is_synchronous_or_not()
    {
        var counter = new RoundTripCounter();

        counter.ReaderExecuting(null!, null!, default);
        counter.NonQueryExecuting(null!, null!, default);
        counter.ScalarExecuting(null!, null!, default);
        await counter.ReaderExecutingAsync(null!, null!, default);
        await counter.NonQueryExecutingAsync(null!, null!, default);
        await counter.ScalarExecutingAsync(null!, null!, default);

        await Assert.That(counter.RoundTrips).IsEqualTo(6);
    }
}
