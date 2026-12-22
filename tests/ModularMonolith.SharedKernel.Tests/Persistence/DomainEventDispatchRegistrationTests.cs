using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

namespace ModularMonolith.SharedKernel.Tests.Persistence;

/// <summary>A context a module would register; it never connects in these tests.</summary>
/// <param name="options">The options built by the registration under test.</param>
public sealed class RegisteredContext(DbContextOptions<RegisteredContext> options) : DbContext(options);

/// <summary>Proves <c>AddModuleDataAccess</c> wires the dispatcher in, which the interceptor's own tests cannot.</summary>
public sealed class DomainEventDispatchRegistrationTests
{
    private static ServiceProvider Build()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{ModuleDataAccess.ConnectionName}"] = "Host=unused;Database=unused",
            })
            .Build();

        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(configuration)
            .AddModuleDataAccess<RegisteredContext>("registered")
            .BuildServiceProvider();
    }

    [Test]
    public async Task AddModuleDataAccess_attaches_the_dispatch_interceptor_to_the_context()
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();

        var context = scope.ServiceProvider.GetRequiredService<RegisteredContext>();
        var interceptors = context.GetService<IDbContextOptions>()
            .FindExtension<CoreOptionsExtension>()!.Interceptors!;

        await Assert.That(interceptors.OfType<DomainEventDispatchInterceptor>().Count()).IsEqualTo(1);
        await Assert.That(interceptors.OfType<DomainEventDispatchInterceptor>().Single())
            .IsSameReferenceAs(scope.ServiceProvider.GetRequiredService<DomainEventDispatchInterceptor>());
    }
}
