using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.ModuleName.Api;
using ModularMonolith.Modules.ModuleName.Infrastructure;
using ModularMonolith.Modules.ModuleName.Infrastructure.Persistence;

namespace ModularMonolith.Modules.ModuleName.IntegrationTests;

public sealed class ModuleNameDbContextTests
{
    [Test]
    public async Task Context_owns_the_schema_the_module_declares()
    {
        using var context = new ModuleNameDbContextFactory().CreateDbContext([]);

        await Assert.That(context.Model.GetDefaultSchema()).IsEqualTo(new ModuleNameModule().Schema);
    }
}
