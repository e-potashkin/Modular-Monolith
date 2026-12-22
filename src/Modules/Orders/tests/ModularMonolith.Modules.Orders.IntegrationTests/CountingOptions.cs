using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Puts a counter on the module's own context and on nothing else, through the seam EF Core offers
/// for exactly this. Nothing in production changes to take the measurement.
/// </summary>
/// <param name="counter">The counter to attach.</param>
internal sealed class CountingOptions(RoundTripCounter counter) : IDbContextOptionsConfiguration<OrdersDbContext>
{
    /// <summary>The registration a test hands to the harness.</summary>
    /// <param name="counter">The counter to attach.</param>
    /// <returns>The registration.</returns>
    public static Action<IServiceCollection> Register(RoundTripCounter counter) =>
        services => services.AddSingleton<IDbContextOptionsConfiguration<OrdersDbContext>>(new CountingOptions(counter));

    public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        optionsBuilder.AddInterceptors(counter);
    }
}
