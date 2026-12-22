using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.SharedKernel.TestUtilities;

/// <summary>
/// Puts a counter on one module's own context, through the seam EF Core offers for exactly this.
/// Nothing in production changes to take the measurement.
/// </summary>
/// <typeparam name="TContext">The context whose round trips are counted.</typeparam>
/// <param name="counter">The counter to attach.</param>
public sealed class CountingOptions<TContext>(RoundTripCounter counter) : IDbContextOptionsConfiguration<TContext>
    where TContext : DbContext
{
    /// <summary>The registration a test hands to its host or harness.</summary>
    /// <param name="counter">The counter to attach.</param>
    /// <returns>The registration.</returns>
    public static Action<IServiceCollection> Register(RoundTripCounter counter) =>
        services => services.AddSingleton<IDbContextOptionsConfiguration<TContext>>(new CountingOptions<TContext>(counter));

    /// <inheritdoc />
    public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        optionsBuilder.AddInterceptors(counter);
    }
}
