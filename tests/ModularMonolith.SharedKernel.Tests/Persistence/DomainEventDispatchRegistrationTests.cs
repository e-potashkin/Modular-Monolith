using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure.Internal;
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

    [Test]
    public async Task The_result_is_scoped_so_two_scopes_do_not_share_failures()
    {
        await using var provider = Build();
        await using var first = provider.CreateAsyncScope();
        await using var second = provider.CreateAsyncScope();

        var a = first.ServiceProvider.GetRequiredService<DomainEventDispatchResult>();
        var again = first.ServiceProvider.GetRequiredService<DomainEventDispatchResult>();
        var b = second.ServiceProvider.GetRequiredService<DomainEventDispatchResult>();

        await Assert.That(a).IsSameReferenceAs(again);
        await Assert.That(a).IsNotSameReferenceAs(b);
    }
}
