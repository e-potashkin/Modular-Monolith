using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Application.Persistence;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Makes a race real rather than hopeful. Starting N tasks and awaiting them all does not prove a
/// race: the first may finish before the second reads, and that interleaving passes even with the
/// rule under test removed. The gate here holds every participant at its first
/// <see cref="IUnitOfWork.SaveChangesAsync"/> until all of them have arrived, so each has already
/// read, and releases them together. The overlap is then guaranteed, not hoped for.
/// </summary>
internal static class ConcurrencyRaceKit
{
    /// <summary>How long a participant waits for the others before the test fails rather than hangs.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>Wraps the module's unit of work so every participant's first save waits for the others.</summary>
    /// <param name="gate">The gate the participants meet at.</param>
    /// <returns>The registration to hand to the harness.</returns>
    public static Action<IServiceCollection> WithGate(SaveGate gate) => services =>
    {
        services.AddSingleton(gate);

        // Scoped, like the registration it replaces: one decorator per request, so "the first
        // save" means the first save of that request and not of the whole test.
        services.AddScoped<IUnitOfWork>(provider =>
            new GatedUnitOfWork(provider.GetRequiredService<OrdersDbContext>(), gate));
    };

    /// <summary>A meeting point: every participant's first save waits until all have arrived.</summary>
    /// <param name="participants">How many requests the test runs at once.</param>
    internal sealed class SaveGate(int participants)
    {
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrived;

        /// <summary>Arrives at the gate and waits for the rest.</summary>
        /// <param name="cancellationToken">Observed while waiting.</param>
        /// <returns>A task that completes once every participant has arrived.</returns>
        public async Task ArriveAndWaitAsync(CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _arrived) >= participants)
            {
                _release.TrySetResult();
            }

            // A participant that never arrives — an attempt refused before it reaches its save —
            // would hang the others forever. The timeout turns that into a failing test instead.
            await _release.Task.WaitAsync(Patience, cancellationToken);
        }
    }

    private sealed class GatedUnitOfWork(IUnitOfWork inner, SaveGate gate) : IUnitOfWork
    {
        private int _gated;

        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _gated, 1) == 0)
            {
                await gate.ArriveAndWaitAsync(cancellationToken);
            }

            return await inner.SaveChangesAsync(cancellationToken);
        }
    }
}
