using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.ModuleName.Application;

namespace ModularMonolith.Modules.ModuleName.UnitTests;

public sealed class ApplicationRegistrationTests
{
    [Test]
    public async Task AddApplication_returns_the_same_collection()
    {
        var services = new ServiceCollection();

        var result = services.AddApplication();

        await Assert.That(result).IsSameReferenceAs(services);
    }
}
