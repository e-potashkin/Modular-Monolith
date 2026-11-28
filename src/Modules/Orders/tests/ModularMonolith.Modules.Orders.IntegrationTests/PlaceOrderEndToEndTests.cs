// SAMPLE: delete this file when you build your own module.
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModularMonolith.Contracts.Orders.Requests;
using ModularMonolith.Contracts.Orders.Responses;
using ModularMonolith.Modules.Orders.Api;
using ModularMonolith.Modules.Orders.Application;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Infrastructure;

using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Order;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// AC-02 in one run: the module is started by its own test with the authentication scheme the
/// skeleton leaves to a deployment, an authenticated caller invokes the example operation over
/// HTTP, and the row lands in the schema the module's own migrations created.
///
/// The other suites each prove one half — the API tests call the operation with persistence
/// substituted, and <see cref="PlaceOrderPersistenceTests"/> stores a row through the handler
/// without going over HTTP. Neither shows the two together, which is what the criterion names.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class PlaceOrderEndToEndTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task An_authenticated_caller_places_an_order_and_the_row_lands_in_the_module_schema(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        await using var host = await StartAsync();

        var response = await host.Client.PostAsJsonAsync(
            "api/v1/orders",
            new PlaceOrderRequest("REF-000123", DateTimeOffset.UtcNow),
            cancellationToken);
        var body = await response.Content.ReadFromJsonAsync<PlaceOrderResponse>(cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);

        // Read back through a context of its own, so the assertion cannot be served from the
        // tracker of the context that wrote it.
        await using var reading = OrdersDatabase.NewContext();
        var stored = await reading.Set<Aggregate>().SingleAsync(cancellationToken);

        await Assert.That(stored.Id).IsEqualTo(body!.Id);
        await Assert.That(stored.Reference).IsEqualTo("REF-000123");
    }

    /// <summary>
    /// The module hosted in memory against the container, composed the way the host composes it:
    /// the shared application services, then the module through its own <c>IModule</c>. Its real
    /// persistence, on the database the module's migrations were applied to.
    /// </summary>
    private static async Task<RunningHost> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();

        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = OrdersDatabase.ConnectionString });

        builder.Services.AddSharedApplication(typeof(PlaceOrderCommand).Assembly);

        // Through the registry, not by hand: AddModules finds the module, calls its own
        // RegisterServices and adds its controllers to the pipeline as an application part. A
        // module that stopped registering its persistence, or whose controllers never reached
        // MVC, must fail here — wiring those by hand would hide exactly that.
        builder.Services.AddModules(builder.Configuration, typeof(OrdersModule).Assembly);
        builder.Services
            .AddAuthentication(ApiTestScheme.Name)
            .AddScheme<ApiTestSchemeOptions, ApiTestScheme>(ApiTestScheme.Name, null);
        builder.Services.AddAuthorization();

        var app = builder.Build();

        try
        {
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            await app.StartAsync();

            return new RunningHost(app, app.GetTestClient());
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    private sealed class RunningHost(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client { get; } = client;

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await app.DisposeAsync();
        }
    }
}
