using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using ModularMonolith.Contracts.Orders.Requests;
using ModularMonolith.Modules.Orders.Api;
using ModularMonolith.Modules.Orders.Api.Controllers.V1;
using ModularMonolith.SharedKernel.Api.Controllers;

namespace ModularMonolith.Modules.Orders.ApiTests;

/// <summary>
/// The shape of the module's HTTP surface: which controllers exist, what opts out of the closed
/// default and by what decision, where identifiers travel, and the wire records. AC-10 is a
/// decision about the Orders controller and nothing else, so the tests pin its extent.
/// </summary>
public sealed class OrdersSurfaceTests
{
    private const string WireNamespace = "ModularMonolith.Contracts.Orders";

    private static readonly Assembly ApiAssembly = typeof(OrdersController).Assembly;
    private static readonly Assembly WireAssembly = typeof(PlaceOrderRequest).Assembly;

    [Test]
    public async Task The_orders_controller_is_the_only_controller_in_the_module_and_it_opts_out_once()
    {
        var controllers = ApiAssembly.GetTypes().Where(t => typeof(ControllerBase).IsAssignableFrom(t)).ToArray();

        await Assert.That(controllers).IsEquivalentTo([typeof(OrdersController)]);
        await Assert.That(typeof(OrdersController).GetCustomAttribute<AllowAnonymousAttribute>(inherit: false)).IsNotNull();
    }

    [Test]
    public async Task The_opt_out_stays_on_the_controller_and_never_reaches_the_base_or_an_action()
    {
        var actionOptOuts = Actions().Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() is not null);

        await Assert.That(typeof(ApiController).GetCustomAttribute<AllowAnonymousAttribute>(inherit: false)).IsNull();
        await Assert.That(typeof(ApiController).GetCustomAttribute<AuthorizeAttribute>(inherit: false)).IsNotNull();
        await Assert.That(actionOptOuts).IsEmpty();
    }

    [Test]
    public async Task The_controller_exposes_exactly_the_four_operations_on_the_contracts_routes()
    {
        var routes = Actions()
            .Select(m => m.GetCustomAttributes<HttpMethodAttribute>().Single())
            .Select(a => $"{a.HttpMethods.Single()} {a.Template ?? string.Empty}")
            .Order()
            .ToArray();

        await Assert.That(routes).IsEquivalentTo(
            new[]
            {
                "GET {id:guid}",
                "POST ",
                "POST {id:guid}/cancel",
                "POST {id:guid}/confirm",
            });
        await Assert.That(typeof(OrdersController).GetCustomAttribute<RouteAttribute>()!.Template).IsEqualTo("api/v1/[controller]");
    }

    [Test]
    public async Task No_identifier_travels_in_a_query_string()
    {
        // A simple-typed action parameter with no route placeholder binds from the query string.
        var offenders = Actions()
            .SelectMany(m => m.GetParameters().Select(p => (Method: m, Parameter: p)))
            .Where(x => x.Parameter.ParameterType == typeof(Guid) || x.Parameter.ParameterType == typeof(string))
            .Where(x => x.Parameter.GetCustomAttribute<FromQueryAttribute>() is not null
                || !(x.Method.GetCustomAttribute<HttpMethodAttribute>()!.Template ?? string.Empty)
                    .Contains("{" + x.Parameter.Name + ":guid}", StringComparison.Ordinal))
            .Select(x => $"{x.Method.Name}.{x.Parameter.Name}")
            .ToArray();

        await Assert.That(offenders).IsEmpty();
    }

    [Test]
    public async Task The_actions_use_only_the_orders_folder_of_the_wire_contract()
    {
        var wireTypes = Actions()
            .SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType))
            .SelectMany(Flatten)
            .Where(t => t.Assembly == WireAssembly)
            .ToArray();

        await Assert.That(wireTypes).IsNotEmpty();
        await Assert.That(wireTypes.Where(t => t.Namespace?.StartsWith(WireNamespace, StringComparison.Ordinal) != true)).IsEmpty();
    }

    [Test]
    public async Task The_place_request_carries_a_reference_and_lines_and_no_placement_moment()
    {
        var properties = typeof(PlaceOrderRequest).GetProperties().Select(p => p.Name).Order().ToArray();

        await Assert.That(properties).IsEquivalentTo(new[] { "Lines", "Reference" });
    }

    [Test]
    public async Task The_read_response_record_carries_the_six_facts_with_the_status_as_a_string()
    {
        var response = WireAssembly.GetType($"{WireNamespace}.Responses.OrderResponse");

        await Assert.That(response).IsNotNull();
        var properties = response!.GetProperties().ToDictionary(p => p.Name, p => p.PropertyType);
        await Assert.That(properties.Keys.Order().ToArray())
            .IsEquivalentTo(new[] { "FollowUpPending", "Id", "Lines", "PlacedOn", "Reference", "Status" });
        await Assert.That(properties["Status"]).IsEqualTo(typeof(string));
        await Assert.That(properties["PlacedOn"]).IsEqualTo(typeof(DateTimeOffset));
        await Assert.That(properties["FollowUpPending"]).IsEqualTo(typeof(bool));
    }

    [Test]
    public async Task The_read_response_line_record_carries_a_product_and_a_quantity()
    {
        var line = WireAssembly.GetType($"{WireNamespace}.Responses.OrderLineResponse");

        await Assert.That(line).IsNotNull();
        var properties = line!.GetProperties().ToDictionary(p => p.Name, p => p.PropertyType);
        await Assert.That(properties.Keys.Order().ToArray()).IsEquivalentTo(new[] { "ProductId", "Quantity" });
        await Assert.That(properties["ProductId"]).IsEqualTo(typeof(Guid));
        await Assert.That(properties["Quantity"]).IsEqualTo(typeof(int));
    }

    private static IEnumerable<MethodInfo> Actions() =>
        typeof(OrdersController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    private static IEnumerable<Type> Flatten(Type type)
    {
        yield return type;
        foreach (var argument in type.IsGenericType ? type.GetGenericArguments() : [])
        {
            foreach (var inner in Flatten(argument))
            {
                yield return inner;
            }
        }
    }
}
