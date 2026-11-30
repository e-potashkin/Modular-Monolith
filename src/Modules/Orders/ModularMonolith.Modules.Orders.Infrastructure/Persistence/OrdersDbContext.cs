using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ModularMonolith.SharedKernel.Application.Persistence;

namespace ModularMonolith.Modules.Orders.Infrastructure.Persistence;

/// <summary>The Orders module's context. It owns one schema and maps nothing outside it.</summary>
/// <param name="options">The options for this context.</param>
public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options), IUnitOfWork
{
    /// <summary>The module's schema: its name, lower-cased, as the module base class spells it.</summary>
    public static readonly string SchemaName = "Orders".ToLower(CultureInfo.InvariantCulture);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(SchemaName);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrdersDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
