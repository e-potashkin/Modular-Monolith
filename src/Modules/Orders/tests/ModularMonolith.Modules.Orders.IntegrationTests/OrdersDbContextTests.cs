using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Orders.Api;
using ModularMonolith.Modules.Orders.Infrastructure;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

public sealed class OrdersDbContextTests
{
    [Test]
    public async Task Context_owns_the_schema_the_module_declares()
    {
        using var context = new OrdersDbContextFactory().CreateDbContext([]);

        await Assert.That(context.Model.GetDefaultSchema()).IsEqualTo(new OrdersModule().Schema);
    }
}
