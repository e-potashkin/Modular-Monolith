using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using ModularMonolith.Modules.ModuleName.Application;
using ModularMonolith.Modules.ModuleName.Infrastructure;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.Modules.ModuleName.Api;

/// <summary>The ModuleName module. The base class supplies its schema, assembly and migration order.</summary>
[Module("ModuleName")]
public sealed class ModuleNameModule : ModuleBase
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
