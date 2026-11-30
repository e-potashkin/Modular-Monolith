using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Orders.Infrastructure.Persistence;

/// <summary>Lets the EF Core command-line tools build the module's context without running the host.</summary>
public sealed class OrdersDbContextFactory : IDesignTimeDbContextFactory<OrdersDbContext>
{
    /// <inheritdoc />
    public OrdersDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<OrdersDbContext>();
        ModuleDataAccess.ConfigureOptions(
            builder,
            DesignTimeConnection.Placeholder,
            OrdersDbContext.SchemaName);

        return new OrdersDbContext(builder.Options);
    }
}
