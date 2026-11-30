using System.Net;
using System.Text.Json;
using ErrorOr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MockQueryable;
using ModularMonolith.Contracts.Orders.Requests;
using ModularMonolith.Modules.Orders.Application.Queries.GetOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.SharedKernel.Application.Messaging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.ApiTests;

/// <summary>
/// The four operations over HTTP, as <c>openapi.yaml</c> states them. Persistence is substituted,
/// so these prove the routes, the status each outcome maps to and the body it carries. The
/// module maps no status code: <c>ApiController</c> does, and the tests that stub the sender
/// show that no action overrides it.
/// </summary>
public sealed class OrdersEndpointTests
{
    private static readonly DateTimeOffset Moment = new(2026, 11, 20, 8, 0, 0, TimeSpan.Zero);

    private static readonly OrderLine[] SeedLines =
    [
        new(Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001"), 3),
        new(Guid.Parse("44444444-dddd-4ddd-8ddd-000000000002"), 1),
    ];

    [Test]
    public async Task A_placement_answers_201_with_a_location_and_the_identifier()
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);

        var response = await host.Client.PostAsJsonAsync("api/v1/orders", Request("ref-1", SeedLines));
        var body = await ReadAsync(response);
        var id = body.RootElement.GetProperty("id").GetGuid();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(response.Headers.Location!.ToString()).EndsWith($"api/v1/orders/{id}");
    }

    [Test]
    public async Task A_matching_retry_answers_201_with_the_identifier_recorded_the_first_time()
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var first = Aggregate.Place("ref-1", SeedLines, Moment).Value;

        // The placement path reads tracked: one read serves both the check and a retry's re-raise.
        host.Repository.GetTrackingQueryable().Returns(_ => new[] { first }.BuildMock());

        var response = await host.Client.PostAsJsonAsync("api/v1/orders", Request("ref-1", SeedLines));
        var body = await ReadAsync(response);

        // A different status would make every retry visible to the caller (AC-04).
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(body.RootElement.GetProperty("id").GetGuid()).IsEqualTo(first.Id);
        await Assert.That(response.Headers.Location!.ToString()).EndsWith($"api/v1/orders/{first.Id}");
        host.Repository.DidNotReceive().Add(Arg.Any<Aggregate>());
    }

    [Test]
    public async Task A_reused_reference_with_different_lines_answers_409_with_its_code()
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var first = Aggregate.Place("ref-1", SeedLines, Moment).Value;

        // The placement path reads tracked: one read serves both the check and a retry's re-raise.
        host.Repository.GetTrackingQueryable().Returns(_ => new[] { first }.BuildMock());

        var response = await host.Client.PostAsJsonAsync(
            "api/v1/orders",
            Request("ref-1", [new OrderLine(SeedLines[0].ProductId, 99)]));
        var body = await ReadAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(body.RootElement.GetProperty("code").GetString()).IsEqualTo("Orders.ReferenceAlreadyUsed");
    }

    /// <summary>
    /// AC-02 lists five invalid inputs. Three are the validator's, but a product identifier that is
    /// not a GUID and a quantity that is not a whole number never reach it: the wire record types
    /// them <c>Guid</c> and <c>int</c>, so model binding refuses them first. The rule is real
    /// either way, and AC-02 requires the caller be told which field is wrong — so it is pinned
    /// here, by posting the raw JSON a typed client cannot produce.
    /// </summary>
    /// <param name="json">The malformed body.</param>
    /// <param name="field">The field the answer must name.</param>
    /// <param name="mustBe">What the answer must say that field has to be.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments("""{"reference":"ref-1","lines":[{"productId":"not-a-guid","quantity":2}]}""", "productId", "Guid")]
    [Arguments("""{"reference":"ref-1","lines":[{"productId":"0199a0d0-1111-7000-8000-000000000001","quantity":2.5}]}""", "quantity", "Int32")]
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

        // AC-02 asks for both halves: which field is wrong, and what the field must be. The key
        // carries the first. Naming the type the value could not become carries the second — a
        // message that only says the value is invalid tells the caller nothing they can act on.
        var said = string.Join(" ", failing.Value.EnumerateArray().Select(message => message.GetString()));
        await Assert.That(said.Contains(mustBe, StringComparison.OrdinalIgnoreCase)).IsTrue();

        host.Repository.DidNotReceive().Add(Arg.Any<Aggregate>());
    }

    [Test]
    public async Task A_placement_that_fails_validation_answers_400_with_the_failing_fields()
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);

        var response = await host.Client.PostAsJsonAsync("api/v1/orders", Request("ref-1", []));
        var body = await ReadAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(body.RootElement.GetProperty("errors").EnumerateObject().Count()).IsGreaterThan(0);
        host.Repository.DidNotReceive().Add(Arg.Any<Aggregate>());
    }

    [Test]
    public async Task An_order_that_is_stored_with_unfinished_follow_up_work_names_itself_in_the_problem()
    {
        var orderId = Guid.CreateVersion7();
        var sender = Substitute.For<ISender>();
        ReturnsError(
            sender,
            Error.Failure(
                OrderErrors.FollowUpIncomplete.Code,
                OrderErrors.FollowUpIncomplete.Description,
                new Dictionary<string, object> { ["orderId"] = orderId }));
        await using var host = await OrdersApiHost.StartAsync(
            withAuthenticationScheme: false,
            services => services.AddScoped(_ => sender));

        var response = await host.Client.PostAsJsonAsync("api/v1/orders", Request("ref-1", SeedLines));
        var body = await ReadAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        await Assert.That(body.RootElement.GetProperty("code").GetString()).IsEqualTo("Orders.FollowUpIncomplete");
        await Assert.That(body.RootElement.GetProperty("orderId").GetGuid()).IsEqualTo(orderId);
    }

    [Test]
    [Arguments("confirm")]
    [Arguments("cancel")]
    public async Task A_transition_answers_204_and_moves_the_order(string verb)
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var order = Aggregate.Place("ref-1", SeedLines, Moment).Value;
        host.Repository.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var response = await host.Client.PostAsync($"api/v1/orders/{order.Id}/{verb}", content: null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(order.Status).IsEqualTo(verb == "confirm" ? OrderStatus.Confirmed : OrderStatus.Cancelled);
        await host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// AC-13 over the wire: a transition whose domain-event handler failed after the commit answers
    /// 500 with the transition path's own code, not 204. The move itself stayed applied, so the
    /// body names the order and the description promises no retry — AC-06 refuses a repeated move.
    /// </summary>
    /// <param name="verb">The transition under test.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments("confirm")]
    [Arguments("cancel")]
    public async Task A_transition_whose_follow_up_failed_answers_500_and_names_the_order(string verb)
    {
        var dispatch = new GrowingDispatchResult();
        await using var host = await OrdersApiHost.StartAsync(
            withAuthenticationScheme: false,
            services => services.AddScoped<IDomainEventDispatchResult>(_ => dispatch));
        var order = Aggregate.Place("ref-1", SeedLines, Moment).Value;
        host.Repository.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        // The failure appears while the save runs, as a post-commit handler's would.
        host.UnitOfWork.When(unit => unit.SaveChangesAsync(Arg.Any<CancellationToken>()))
            .Do(_ => dispatch.Fail());

        var response = await host.Client.PostAsync($"api/v1/orders/{order.Id}/{verb}", content: null);
        var body = await ReadAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        await Assert.That(body.RootElement.GetProperty("code").GetString())
            .IsEqualTo("Orders.TransitionFollowUpIncomplete");
        await Assert.That(body.RootElement.GetProperty("orderId").GetGuid()).IsEqualTo(order.Id);
        await Assert.That(order.Status).IsEqualTo(verb == "confirm" ? OrderStatus.Confirmed : OrderStatus.Cancelled);
    }

    [Test]
    [Arguments("confirm")]
    [Arguments("cancel")]
    public async Task A_transition_the_state_forbids_answers_409_with_its_code(string verb)
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var order = Aggregate.Place("ref-1", SeedLines, Moment).Value;
        order.Cancel(Moment);
        host.Repository.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var response = await host.Client.PostAsync($"api/v1/orders/{order.Id}/{verb}", content: null);
        var body = await ReadAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(body.RootElement.GetProperty("code").GetString()).IsEqualTo("Orders.StateTransitionNotAllowed");
    }

    [Test]
    [Arguments("confirm")]
    [Arguments("cancel")]
    public async Task A_transition_that_lost_a_race_answers_409_with_its_code(string verb)
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var order = Aggregate.Place("ref-1", SeedLines, Moment).Value;
        host.Repository.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        host.UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException());

        var response = await host.Client.PostAsync($"api/v1/orders/{order.Id}/{verb}", content: null);
        var body = await ReadAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(body.RootElement.GetProperty("code").GetString()).IsEqualTo("Orders.OrderChangedConcurrently");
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
        // The host registers no JsonStringEnumConverter, so a string here is the application layer's.
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var order = Aggregate.Place("ref-1", SeedLines, Moment).Value;
        if (status == OrderStatusWire.Confirmed)
        {
            order.Confirm(Moment);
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
            .IsEquivalentTo(new[] { "followUpPending", "id", "lines", "placedOn", "reference", "status" });
        await Assert.That(root.GetProperty("id").GetGuid()).IsEqualTo(order.Id);
        await Assert.That(root.GetProperty("reference").GetString()).IsEqualTo("ref-1");
        await Assert.That(root.GetProperty("status").GetString()).IsEqualTo(status);
        await Assert.That(root.GetProperty("placedOn").GetDateTimeOffset()).IsEqualTo(Moment);
        await Assert.That(root.GetProperty("followUpPending").GetBoolean()).IsFalse();

        var lines = root.GetProperty("lines").EnumerateArray().ToArray();
        await Assert.That(lines.Length).IsEqualTo(2);
        await Assert.That(lines[0].GetProperty("productId").GetGuid()).IsEqualTo(SeedLines[0].ProductId);
        await Assert.That(lines[0].GetProperty("quantity").GetInt32()).IsEqualTo(3);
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
        // AC-10. With no scheme an inherited [Authorize] would raise instead of answering. A 404
        // here must be the module's own (it carries a code); a routing miss carries no body.
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST" && path == "api/v1/orders")
        {
            request.Content = JsonContent.Create(Request("ref-1", SeedLines));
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
            request.Content = JsonContent.Create(Request("ref-1", SeedLines));
        }

        var response = await host.Client.SendAsync(request);
        var body = await ReadAsync(response);

        await Assert.That((int)response.StatusCode).IsEqualTo(expected);
        await Assert.That(body.RootElement.GetProperty("code").GetString()).IsEqualTo("Test.Code");
    }

    private static PlaceOrderRequest Request(string reference, IEnumerable<OrderLine> lines) =>
        new(reference, [.. lines.Select(line => new OrderLineRequest(line.ProductId, line.Quantity))]);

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

/// <summary>A dispatch result whose failure count grows on demand, as a post-commit handler's would.</summary>
internal sealed class GrowingDispatchResult : IDomainEventDispatchResult
{
    private readonly List<DomainEventHandlerFailure> _failures = [];

    public int Succeeded => 0;

    public IReadOnlyList<DomainEventHandlerFailure> Failures => _failures;

    public void Fail() =>
        _failures.Add(new DomainEventHandlerFailure(typeof(GrowingDispatchResult), new InvalidOperationException("failed")));
}
