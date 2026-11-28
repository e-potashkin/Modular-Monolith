using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Application;
using ModularMonolith.Modules.Orders.Infrastructure;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.Modules.Orders.Api;

/// <summary>The Orders module. The base class supplies its schema, assembly and migration order.</summary>
[Module("Orders")]
public sealed class OrdersModule : ModuleBase
{
    /// <inheritdoc />
    public override void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);

        services
            .AddApplication()
            .AddInfrastructure(MigrationOrder)
            .AddApi();
    }
}
