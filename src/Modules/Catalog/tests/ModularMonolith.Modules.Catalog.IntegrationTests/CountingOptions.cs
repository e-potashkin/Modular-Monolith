using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

/// <summary>
/// Puts a counter on the module's own context and on nothing else, through the seam EF Core offers
/// for exactly this. Nothing in production changes to take the measurement.
/// </summary>
/// <param name="counter">The counter to attach.</param>
internal sealed class CountingOptions(RoundTripCounter counter) : IDbContextOptionsConfiguration<CatalogDbContext>
{
    public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        optionsBuilder.AddInterceptors(counter);
    }
}
