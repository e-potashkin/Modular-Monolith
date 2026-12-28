using System.Net;
using System.Text.Json;
using ErrorOr;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using MockQueryable;
using ModularMonolith.Contracts.Orders.Requests;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Orders.Application.Queries.GetOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;
using NSubstitute;

namespace ModularMonolith.Modules.Orders.ApiTests;

/// <summary>
/// The four operations over HTTP. Persistence is substituted,
/// so these prove the routes, the status each outcome maps to and the body it carries. The
/// module maps no status code: <c>ApiController</c> does, and the tests that stub the sender
/// show that no action overrides it.
/// </summary>
public sealed class OrdersEndpointTests
{
    private static readonly DateTimeOffset Moment = new(2026, 11, 20, 8, 0, 0, TimeSpan.Zero);

    private static readonly OrderLine[] SeedLines =
    [
        OrderLine.Create(Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001"), Quantity.Create(3).Value, FakeProductAvailabilityService.Price).Value,
        OrderLine.Create(Guid.Parse("44444444-dddd-4ddd-8ddd-000000000002"), Quantity.Create(1).Value, FakeProductAvailabilityService.Price).Value,
    ];

    [Test]
    public async Task A_placement_answers_201_with_a_location_and_the_identifier()
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);

        var response = await host.Client.PostAsJsonAsync("api/v1/orders", Request(SeedLines));
        var body = await ReadAsync(response);
        var id = body.RootElement.GetProperty("id").GetGuid();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(response.Headers.Location!.ToString()).EndsWith($"api/v1/orders/{id}");
    }

    /// <summary>
    /// The validator checks everything that makes an order invalid. A product identifier that is
    /// not a GUID and a quantity that is not a whole number never reach it: the wire record types
    /// them <c>Guid</c> and <c>int</c>, so model binding refuses them first. The rule is real
    /// either way, and the caller must be told which field is wrong — so it is pinned
    /// here, by posting the raw JSON a typed client cannot produce.
    /// </summary>
    /// <param name="json">The malformed body.</param>
    /// <param name="field">The field the answer must name.</param>
    /// <param name="mustBe">What the answer must say that field has to be.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments("""{"lines":[{"productId":"not-a-guid","quantity":2}]}""", "productId", "Guid")]
    [Arguments("""{"lines":[{"productId":"0199a0d0-1111-7000-8000-000000000001","quantity":2.5}]}""", "quantity", "Int32")]
    public async Task A_placement_whose_field_cannot_even_be_bound_answers_400_saying_which_field_and_what_it_must_be(
        string json,
        string field,
        string mustBe)
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        var response = await host.Client.PostAsync("api/v1/orders", content);
        var body = await ReadAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var failing = body.RootElement.GetProperty("errors").EnumerateObject()
            .Single(property => property.Name.Contains(field, StringComparison.OrdinalIgnoreCase));

        // The answer needs both halves: which field is wrong, and what the field must be. The key
        // carries the first. Naming the type the value could not become carries the second — a
        // message that only says the value is invalid tells the caller nothing they can act on.
        var said = string.Join(" ", failing.Value.EnumerateArray().Select(message => message.GetString()));
        await Assert.That(said.Contains(mustBe, StringComparison.OrdinalIgnoreCase)).IsTrue();

        host.Repository.DidNotReceive().Add(Arg.Any<Order>());
    }

    /// <summary>A line the caller left out, or left half empty, is the caller's mistake and is answered as one.</summary>
    /// <param name="json">The malformed body.</param>
    /// <param name="named">What the answer must name.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments("""{"lines":[null]}""", "Lines[0]")]
    [Arguments("""{"lines":[null,null]}""", "Lines[1]")]
    [Arguments("""{"lines":[{"quantity":2}]}""", "productId")]
    public async Task A_placement_with_an_incomplete_line_answers_400_and_asks_the_catalog_nothing(string json, string named)
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        var response = await host.Client.PostAsync("api/v1/orders", content);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains(named);
        await Assert.That(host.Catalog.Questions).IsEmpty();
        host.Repository.DidNotReceive().Add(Arg.Any<Order>());
    }

    [Test]
    public async Task A_placement_that_fails_validation_answers_400_with_the_failing_fields()
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);

        var response = await host.Client.PostAsJsonAsync("api/v1/orders", Request([]));
        var body = await ReadAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(body.RootElement.GetProperty("errors").EnumerateObject().Count()).IsGreaterThan(0);
        host.Repository.DidNotReceive().Add(Arg.Any<Order>());
    }

    /// <summary>The refusal in the words of the contract: every refused product, each with its own reason.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_placement_with_products_that_cannot_be_ordered_answers_409_listing_each()
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var (held, unknown, discontinued) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        host.Catalog.Answer(new ProductAvailability.NotHeld(unknown));
        host.Catalog.Answer(new ProductAvailability.Discontinued(discontinued));

        var response = await host.Client.PostAsJsonAsync(
            "api/v1/orders",
            new PlaceOrderRequest([new(held, 1), new(discontinued, 1), new(unknown, 1)]));
        var root = (await ReadAsync(response)).RootElement;

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(root.GetProperty("code").GetString()).IsEqualTo("Orders.ProductsCannotBeOrdered");
        await Assert.That(root.GetProperty("products").EnumerateArray().Select(product => product.GetRawText())).IsEquivalentTo(
        [
            $$"""{"productId":"{{discontinued}}","reason":"discontinued"}""",
            $$"""{"productId":"{{unknown}}","reason":"notHeld"}""",
        ]);
        host.Repository.DidNotReceive().Add(Arg.Any<Order>());
    }

    [Test]
    [Arguments("confirm")]
    [Arguments("cancel")]
    public async Task A_transition_answers_204_and_moves_the_order(string verb)
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var order = Order.Place(SeedLines, [], Moment).Value;
        host.Repository.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var response = await host.Client.PostAsync($"api/v1/orders/{order.Id}/{verb}", content: null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(order.Status).IsEqualTo(verb == "confirm" ? OrderStatus.Confirmed : OrderStatus.Cancelled);
        await host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    [Arguments("confirm")]
    [Arguments("cancel")]
    public async Task A_transition_the_state_forbids_answers_409_with_its_code(string verb)
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var order = Order.Place(SeedLines, [], Moment).Value;
        order.Cancel(Moment);
        host.Repository.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var response = await host.Client.PostAsync($"api/v1/orders/{order.Id}/{verb}", content: null);
        var body = await ReadAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(body.RootElement.GetProperty("code").GetString()).IsEqualTo("Orders.StateTransitionNotAllowed");
    }

    /// <summary>A confirm refuses in the same words as a placement.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_confirm_with_products_that_can_no_longer_be_ordered_answers_409_listing_each()
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var order = Order.Place(SeedLines, [], Moment).Value;
        host.Repository.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        host.Catalog.Answer(new ProductAvailability.Discontinued(SeedLines[0].ProductId));
        host.Catalog.Answer(new ProductAvailability.NotHeld(SeedLines[1].ProductId));

        var response = await host.Client.PostAsync($"api/v1/orders/{order.Id}/confirm", content: null);
        var root = (await ReadAsync(response)).RootElement;

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(root.GetProperty("title").GetString()).IsEqualTo("One or more products cannot be ordered.");
        await Assert.That(root.GetProperty("products").EnumerateArray().Select(product => product.GetRawText())).IsEquivalentTo(
        [
            $$"""{"productId":"{{SeedLines[0].ProductId}}","reason":"discontinued"}""",
            $$"""{"productId":"{{SeedLines[1].ProductId}}","reason":"notHeld"}""",
        ]);
    }

    [Test]
    [Arguments("POST", "confirm")]
    [Arguments("POST", "cancel")]
    [Arguments("GET", "")]
    public async Task An_unknown_order_answers_404_with_its_code(string method, string verb)
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var path = $"api/v1/orders/{Guid.CreateVersion7()}" + (verb.Length == 0 ? string.Empty : $"/{verb}");

        var response = await host.Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));
        var body = await ReadAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(body.RootElement.GetProperty("code").GetString()).IsEqualTo("Orders.OrderNotFound");
    }

    [Test]
    [Arguments(OrderStatusWire.Placed)]
    [Arguments(OrderStatusWire.Confirmed)]
    [Arguments(OrderStatusWire.Cancelled)]
    public async Task A_read_returns_the_order_with_a_lower_case_status_and_no_enum_converter(string status)
    {
        // The host registers no JsonStringEnumConverter, so a string here is the controller's.
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var order = Order.Place(SeedLines, [], Moment).Value;
        if (status == OrderStatusWire.Confirmed)
        {
            order.Confirm([], Moment);
        }
        else if (status == OrderStatusWire.Cancelled)
        {
            order.Cancel(Moment);
        }

        host.Repository.GetQueryable().Returns(_ => new[] { order }.BuildMock());

        var response = await host.Client.GetAsync($"api/v1/orders/{order.Id}");
        var root = (await ReadAsync(response)).RootElement;

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(root.EnumerateObject().Select(p => p.Name).Order().ToArray())
            .IsEquivalentTo(new[] { "id", "lines", "placedOn", "status" });
        await Assert.That(root.GetProperty("id").GetGuid()).IsEqualTo(order.Id);
        await Assert.That(root.GetProperty("status").GetString()).IsEqualTo(status);
        await Assert.That(root.GetProperty("placedOn").GetDateTimeOffset()).IsEqualTo(Moment);

        var lines = root.GetProperty("lines").EnumerateArray().ToArray();
        await Assert.That(lines.Length).IsEqualTo(2);
        await Assert.That(lines[0].GetProperty("productId").GetGuid()).IsEqualTo(SeedLines[0].ProductId);
        await Assert.That(lines[0].GetProperty("quantity").GetInt32()).IsEqualTo(3);
        await Assert.That(lines[0].GetProperty("price").GetDecimal()).IsEqualTo(FakeProductAvailabilityService.Price);
    }

    [Test]
    [Arguments("POST", "api/v1/orders", 201)]
    [Arguments("GET", "api/v1/orders/00000000-0000-7000-8000-000000000001", 404)]
    [Arguments("POST", "api/v1/orders/00000000-0000-7000-8000-000000000001/confirm", 404)]
    [Arguments("POST", "api/v1/orders/00000000-0000-7000-8000-000000000001/cancel", 404)]
    public async Task Every_route_serves_the_request_when_no_authentication_scheme_is_registered(
        string method,
        string path,
        int expected)
    {
        // With no scheme, an inherited [Authorize] would raise instead of answering. A 404
        // here must be the module's own (it carries a code); a routing miss carries no body.
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST" && path == "api/v1/orders")
        {
            request.Content = JsonContent.Create(Request(SeedLines));
        }

        var response = await host.Client.SendAsync(request);

        await Assert.That((int)response.StatusCode).IsEqualTo(expected);
        if (expected == 404)
        {
            var body = await ReadAsync(response);
            await Assert.That(body.RootElement.GetProperty("code").GetString()).IsEqualTo("Orders.OrderNotFound");
        }
    }

    [Test]
    [Arguments("POST", "", "Conflict", 409)]
    [Arguments("POST", "", "Failure", 500)]
    [Arguments("POST", "", "Custom", 422)]
    [Arguments("POST", "/confirm", "Conflict", 409)]
    [Arguments("POST", "/confirm", "NotFound", 404)]
    [Arguments("POST", "/confirm", "Failure", 500)]
    [Arguments("POST", "/confirm", "Custom", 422)]
    [Arguments("POST", "/cancel", "Conflict", 409)]
    [Arguments("POST", "/cancel", "NotFound", 404)]
    [Arguments("POST", "/cancel", "Failure", 500)]
    [Arguments("POST", "/cancel", "Custom", 422)]
    [Arguments("GET", "", "NotFound", 404)]
    [Arguments("GET", "", "Failure", 500)]
    [Arguments("GET", "", "Custom", 422)]
    public async Task Every_action_leaves_the_status_to_the_shared_base_controller(
        string method,
        string suffix,
        string errorType,
        int expected)
    {
        // The module maps no status code: whatever the handler's error type, the action renders
        // it through ApiController.Problem and adds nothing of its own.
        var error = errorType switch
        {
            "Conflict" => Error.Conflict("Test.Code", "d"),
            "NotFound" => Error.NotFound("Test.Code", "d"),
            "Failure" => Error.Failure("Test.Code", "d"),
            _ => Error.Custom(422, "Test.Code", "d"),
        };
        var sender = Substitute.For<ISender>();
        ReturnsError(sender, error);
        await using var host = await OrdersApiHost.StartAsync(
            withAuthenticationScheme: false,
            services => services.AddScoped(_ => sender));
        var isPlace = method == "POST" && suffix.Length == 0;
        var path = isPlace ? "api/v1/orders" : $"api/v1/orders/{Guid.CreateVersion7()}{suffix}";
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (isPlace)
        {
            request.Content = JsonContent.Create(Request(SeedLines));
        }

        var response = await host.Client.SendAsync(request);
        var body = await ReadAsync(response);

        await Assert.That((int)response.StatusCode).IsEqualTo(expected);
        await Assert.That(body.RootElement.GetProperty("code").GetString()).IsEqualTo("Test.Code");
    }

    private static PlaceOrderRequest Request(IEnumerable<OrderLine> lines) =>
        new([.. lines.Select(line => new OrderLineRequest(line.ProductId, line.Quantity.Value))]);

    // An empty body reads as {}, so a missing route fails on the status assertion and not inside the parser.
    private static async Task<JsonDocument> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(text.Length == 0 ? "{}" : text);
    }

    private static void ReturnsError(ISender sender, Error error)
    {
        sender.Send(Arg.Any<IRequest<ErrorOr<Guid>>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ErrorOr<Guid>>(error));
        sender.Send(Arg.Any<IRequest<ErrorOr<Success>>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ErrorOr<Success>>(error));
        sender.Send(Arg.Any<IRequest<ErrorOr<OrderDetails>>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ErrorOr<OrderDetails>>(error));
    }

    private static class OrderStatusWire
    {
        public const string Placed = "placed";
        public const string Confirmed = "confirmed";
        public const string Cancelled = "cancelled";
    }
}
