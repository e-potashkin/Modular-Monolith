using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Counts the round trips a request's own context makes to the database — one per command the
/// provider executes, however many statements that command carries. Counting statements instead
/// would make the figure grow with the order's lines, which the batched insert does not.
///
/// What it does not see is as deliberate as what it does. It is registered on the module's
/// context alone, so the work a domain-event handler does after the commit, on a context of its
/// own, falls outside — as spec §6 says it must. The commit itself is not a command and is not
/// counted either.
/// </summary>
internal sealed class RoundTripCounter : DbCommandInterceptor
{
    private int _roundTrips;

    /// <summary>How many round trips have been counted since the last reset.</summary>
    public int RoundTrips => Volatile.Read(ref _roundTrips);

    /// <summary>Forgets what was counted so far, so a test can measure one command alone.</summary>
    public void Reset() => Interlocked.Exchange(ref _roundTrips, 0);

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _roundTrips);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _roundTrips);
        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _roundTrips);
        return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }
}
