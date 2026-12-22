using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Catalog.Api;
using ModularMonolith.Modules.Catalog.Infrastructure;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

public sealed class CatalogDbContextTests
{
    [Test]
    public async Task Context_owns_the_schema_the_module_declares()
    {
        using var context = new CatalogDbContextFactory().CreateDbContext([]);

        await Assert.That(context.Model.GetDefaultSchema()).IsEqualTo(new CatalogModule().Schema);
    }
}
