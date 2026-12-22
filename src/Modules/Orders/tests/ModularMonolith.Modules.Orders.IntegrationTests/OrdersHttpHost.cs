using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Orders.Api;
using ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Application;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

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
internal sealed class OrdersHttpHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private OrdersHttpHost(WebApplication app, HttpClient client)
    {
        _app = app;
        Client = client;
    }

    /// <summary>Calls the module's endpoints over HTTP.</summary>
    public HttpClient Client { get; }

    /// <summary>Starts the module.</summary>
    /// <param name="minimumLogLevel">
    /// How much the host logs. The measurement suites raise it, because a line per request per
    /// framework turns a latency figure into a measurement of console writes.
    /// </param>
    /// <returns>The started host.</returns>
    public static async Task<OrdersHttpHost> StartAsync(LogLevel minimumLogLevel = LogLevel.Information)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.SetMinimumLevel(minimumLogLevel);

        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = OrdersDatabase.ConnectionString });

        builder.Services.AddSharedApplication(typeof(PlaceOrderCommand).Assembly);
        builder.Services.AddModules(builder.Configuration, typeof(OrdersModule).Assembly);
        builder.Services.AddSingleton<IProductCatalog>(new FakeProductCatalog());
        builder.Services.AddAuthorization();

        var app = builder.Build();

        try
        {
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            await app.StartAsync();

            return new OrdersHttpHost(app, app.GetTestClient());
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
