// SAMPLE: delete this file when you build your own module.
using System.Net;
using Microsoft.EntityFrameworkCore;
using ModularMonolith.Contracts.Orders.Requests;
using ModularMonolith.Contracts.Orders.Responses;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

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

        await using var host = await OrdersHttpHost.StartAsync();

        var response = await host.Client.PostAsJsonAsync(
            "api/v1/orders",
            new PlaceOrderRequest("REF-000123", [new OrderLineRequest(Guid.CreateVersion7(), 1)]),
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
}
