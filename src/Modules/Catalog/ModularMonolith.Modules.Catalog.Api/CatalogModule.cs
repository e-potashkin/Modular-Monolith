using Microsoft.Extensions.Configuration;

using ModularMonolith.Modules.Catalog.Application;
using ModularMonolith.Modules.Catalog.Infrastructure;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.Modules.Catalog.Api;

/// <summary>The Catalog module. The base class supplies its schema, assembly and migration order.</summary>
[Module("Catalog")]
public sealed class CatalogModule : ModuleBase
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
