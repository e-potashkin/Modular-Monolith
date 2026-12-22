using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ModularMonolith.SharedKernel.TestUtilities;

/// <summary>
/// Counts the round trips a request's own context makes to the database — one per command the
/// provider executes, however many statements that command carries. Counting statements instead
/// would make the figure grow with the rows of one batched insert.
///
/// It sees only the contexts it is attached to. The commit itself is not a command and is not
/// counted, and neither is the work after it: that work runs on a context of its own.
/// </summary>
public sealed class RoundTripCounter : DbCommandInterceptor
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

    /// <inheritdoc />
    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        Interlocked.Increment(ref _roundTrips);
        return base.ReaderExecuting(command, eventData, result);
    }

    /// <inheritdoc />
    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result)
    {
        Interlocked.Increment(ref _roundTrips);
        return base.NonQueryExecuting(command, eventData, result);
    }

    /// <inheritdoc />
    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result)
    {
        Interlocked.Increment(ref _roundTrips);
        return base.ScalarExecuting(command, eventData, result);
    }
}
