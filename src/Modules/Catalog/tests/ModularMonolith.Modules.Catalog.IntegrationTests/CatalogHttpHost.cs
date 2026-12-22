using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Catalog.Api;
using ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;
using ModularMonolith.SharedKernel.Api.ErrorHandling;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Infrastructure;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

/// <summary>
/// The module hosted in memory against the container, composed the way the host composes it: the
/// shared application services, then the module through its own <c>IModule</c>, on the real
/// persistence the module's migrations built.
///
/// Through the registry, not by hand: <c>AddModules</c> finds the module, calls its own
/// <c>RegisterServices</c> and adds its controllers to the pipeline as an application part. A
/// module that stopped registering its persistence, or whose controllers never reached MVC, must
/// fail here — wiring those by hand would hide exactly that.
/// </summary>
internal sealed class CatalogHttpHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private CatalogHttpHost(WebApplication app, HttpClient client)
    {
        _app = app;
        Client = client;
    }

    /// <summary>Calls the module's endpoints over HTTP.</summary>
    public HttpClient Client { get; }

    /// <summary>The host's services, for what another module reaches without going over HTTP.</summary>
    public IServiceProvider Services => _app.Services;

    /// <summary>Starts the module.</summary>
    /// <param name="configureServices">Runs last, so a test can add to or replace a registration.</param>
    /// <returns>The started host.</returns>
    public static async Task<CatalogHttpHost> StartAsync(Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();

        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = CatalogDatabase.ConnectionString });

        builder.Services.AddSharedApplication(typeof(AddProductCommand).Assembly);
        builder.Services.AddModules(builder.Configuration, typeof(CatalogModule).Assembly);
        builder.Services.AddInMemoryEventBus();
        builder.Services.AddUnhandledExceptionHandler();
        builder.Services.AddAuthorization();
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();

        try
        {
            app.UseExceptionHandler();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            await app.StartAsync();

            return new CatalogHttpHost(app, app.GetTestClient());
        }
        catch
        {
            // The host is only owned by this type once it is constructed. Without this, a failed
            // start leaks the built host and its test server, one per failing test.
            await app.DisposeAsync();
            throw;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}
