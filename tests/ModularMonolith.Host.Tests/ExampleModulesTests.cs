using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Infrastructure.HealthChecks;
using ModularMonolith.SharedKernel.Infrastructure.Messaging;
using ModularMonolith.SharedKernel.TestUtilities;
using Npgsql;

namespace ModularMonolith.Host.Tests;

/// <summary>
/// The two example modules together in the real host, over HTTP and with no credentials: Orders asks
/// the Catalog before it places an order, and open orders follow a discontinued product.
///
/// The reaction can finish before the caller reads its answer, so no test asserts which came first.
/// </summary>
public sealed class ExampleModulesTests
{
    private const string ReactedEvent = "ProductDiscontinuedModuleEvent";

    [Test]
    public async Task Open_orders_follow_a_discontinued_product_within_five_seconds(CancellationToken cancellationToken)
    {
        ExampleModulesHost.SkipIfUnavailable();
        await using var factory = ExampleModulesHost.Create();
        using var client = factory.CreateClient();
        var discontinued = await ExampleModulesHost.AddProductAsync(client, cancellationToken);
        var kept = await ExampleModulesHost.AddProductAsync(client, cancellationToken);
        var first = await ExampleModulesHost.PlaceOrderAsync(client, cancellationToken, discontinued, kept);
        var second = await ExampleModulesHost.PlaceOrderAsync(client, cancellationToken, discontinued);
        var confirmed = await ExampleModulesHost.PlaceOrderAsync(client, cancellationToken, discontinued);
        var other = await ExampleModulesHost.PlaceOrderAsync(client, cancellationToken, kept);
        await PostAsync(client, $"api/v1/orders/{confirmed}/confirm", cancellationToken);

        await PostAsync(client, $"api/v1/products/{discontinued}/discontinue", cancellationToken);

        await EventuallyAsync(
            async () => await StatusAsync(client, "orders", first, cancellationToken) == "cancelled"
                && await StatusAsync(client, "orders", second, cancellationToken) == "cancelled",
            cancellationToken);
        await Assert.That(await StatusAsync(client, "orders", confirmed, cancellationToken)).IsEqualTo("confirmed");
        await Assert.That(await StatusAsync(client, "orders", other, cancellationToken)).IsEqualTo("placed");
    }

    [Test]
    public async Task Open_orders_follow_a_deleted_product_within_five_seconds(CancellationToken cancellationToken)
    {
        ExampleModulesHost.SkipIfUnavailable();
        await using var factory = ExampleModulesHost.Create();
        using var client = factory.CreateClient();
        var deleted = await ExampleModulesHost.AddProductAsync(client, cancellationToken);
        var order = await ExampleModulesHost.PlaceOrderAsync(client, cancellationToken, deleted);

        using var response = await client.DeleteAsync(
            new Uri($"api/v1/products/{deleted}", UriKind.Relative), cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await EventuallyAsync(
            async () => await StatusAsync(client, "orders", order, cancellationToken) == "cancelled",
            cancellationToken);
    }

    [Test]
    public async Task A_reaction_that_fails_leaves_the_orders_open_and_the_product_discontinued(CancellationToken cancellationToken)
    {
        ExampleModulesHost.SkipIfUnavailable();
        var log = new ReaderLog();
        await using var factory = ExampleModulesHost.Create(services =>
        {
            ReplaceReactionWithOneThatThrows(services);
            services.AddSingleton<ILogger<ModuleEventReader>>(log);
        });
        using var client = factory.CreateClient();
        var product = await ExampleModulesHost.AddProductAsync(client, cancellationToken);
        var first = await ExampleModulesHost.PlaceOrderAsync(client, cancellationToken, product);
        var second = await ExampleModulesHost.PlaceOrderAsync(client, cancellationToken, product);

        await PostAsync(client, $"api/v1/products/{product}/discontinue", cancellationToken);

        await EventuallyAsync(() => Task.FromResult(!log.Entries.IsEmpty), cancellationToken);
        await Assert.That(await StatusAsync(client, "products", product, cancellationToken)).IsEqualTo("discontinued");
        await Assert.That(await StatusAsync(client, "orders", first, cancellationToken)).IsEqualTo("placed");
        await Assert.That(await StatusAsync(client, "orders", second, cancellationToken)).IsEqualTo("placed");

        var entry = log.Entries.Single();
        await Assert.That(entry).Contains(ReactedEvent);
        await Assert.That(entry).Contains("ThrowingReaction");
        await Assert.That(entry).DoesNotContain(ThrowingReaction<object>.Message);
        await Assert.That(entry).DoesNotContain(product.ToString());
    }

    /// <summary>
    /// Each line carries the Catalog's own price at the moment of the placement. The Catalog
    /// offers no price change, so the test changes the row itself to show that the line is a copy.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Each_order_line_keeps_the_price_the_catalog_had_when_the_order_was_placed(CancellationToken cancellationToken)
    {
        ExampleModulesHost.SkipIfUnavailable();
        await using var factory = ExampleModulesHost.Create();
        using var client = factory.CreateClient();
        var cheap = await ExampleModulesHost.AddProductAsync(client, 3.25m, cancellationToken);
        var dear = await ExampleModulesHost.AddProductAsync(client, 980.10m, cancellationToken);
        var order = await ExampleModulesHost.PlaceOrderAsync(client, cancellationToken, cheap, dear);
        var expected = new Dictionary<Guid, decimal> { [cheap] = 3.25m, [dear] = 980.10m };

        await Assert.That(await LinePricesAsync(client, order, cancellationToken)).IsEquivalentTo(expected);

        await using (var connection = new NpgsqlConnection(ExampleModulesHost.ConnectionString))
        {
            await connection.OpenAsync(cancellationToken);
            await using var change = new NpgsqlCommand("""UPDATE catalog.products SET "Price" = 1 WHERE "Id" = @id""", connection);
            change.Parameters.AddWithValue("id", dear);
            await Assert.That(await change.ExecuteNonQueryAsync(cancellationToken)).IsEqualTo(1);
        }

        await Assert.That(await LinePricesAsync(client, order, cancellationToken)).IsEquivalentTo(expected);
    }

    [Test]
    public async Task An_order_the_catalog_refuses_names_every_refused_product(CancellationToken cancellationToken)
    {
        ExampleModulesHost.SkipIfUnavailable();
        await using var factory = ExampleModulesHost.Create();
        using var client = factory.CreateClient();
        var unknown = Guid.CreateVersion7();
        var active = await ExampleModulesHost.AddProductAsync(client, cancellationToken);
        var discontinued = await ExampleModulesHost.AddProductAsync(client, cancellationToken);
        await PostAsync(client, $"api/v1/products/{discontinued}/discontinue", cancellationToken);

        using var response = await client.PostAsJsonAsync(
            "api/v1/orders", ExampleModulesHost.OrderFor(unknown, active, discontinued), cancellationToken);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(body.RootElement.GetProperty("code").GetString()).IsEqualTo("Orders.ProductsCannotBeOrdered");
        await Assert.That(body.RootElement.GetProperty("products").EnumerateArray().Select(product => product.GetRawText())).IsEquivalentTo(
        [
            $$"""{"productId":"{{unknown}}","reason":"notHeld"}""",
            $$"""{"productId":"{{discontinued}}","reason":"discontinued"}""",
        ]);
    }

    /// <summary>
    /// The budget is two round trips before the commit. Placement spends one on the Catalog's read
    /// and one on the write of the order and its lines, however many products the order names.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_placement_makes_one_read_through_the_catalog_and_one_write(CancellationToken cancellationToken)
    {
        ExampleModulesHost.SkipIfUnavailable();
        var counters = new Dictionary<string, RoundTripCounter>(StringComparer.Ordinal);
        await using var factory = ExampleModulesHost.Create(services => CountEveryModuleContext(services, counters));
        using var client = factory.CreateClient();
        var products = new List<Guid>();
        for (var index = 0; index < 5; index++)
        {
            products.Add(await ExampleModulesHost.AddProductAsync(client, cancellationToken));
        }

        foreach (var counter in counters.Values)
        {
            counter.Reset();
        }

        await ExampleModulesHost.PlaceOrderAsync(client, cancellationToken, [.. products]);

        await Assert.That(counters["CatalogDbContext"].RoundTrips).IsEqualTo(1);
        await Assert.That(counters["OrdersDbContext"].RoundTrips).IsEqualTo(1);
        await Assert.That(counters.Values.Sum(counter => counter.RoundTrips)).IsEqualTo(2);
    }

    [Test]
    public async Task The_migration_pass_prepares_each_module_in_its_own_schema(CancellationToken cancellationToken)
    {
        ExampleModulesHost.SkipIfUnavailable();

        await Assert.That(ExampleModulesHost.Pass!.Failed).IsEmpty();
        await Assert.That(ExampleModulesHost.Pass.Succeeded).IsEquivalentTo(["Catalog", "Orders"]);

        await using var connection = new NpgsqlConnection(ExampleModulesHost.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT table_schema || '.' || table_name FROM information_schema.tables WHERE table_schema NOT IN ('pg_catalog', 'information_schema')",
            connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var tables = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            tables.Add(reader.GetString(0));
        }

        await Assert.That(tables.Where(table => table.EndsWith("__EFMigrationsHistory", StringComparison.Ordinal))).IsEquivalentTo(
        [
            "catalog.__EFMigrationsHistory",
            "orders.__EFMigrationsHistory",
        ]);
        await Assert.That(tables).Contains("catalog.products");
        await Assert.That(tables).Contains("orders.orders");
        await Assert.That(tables).Contains("orders.order_lines");
    }

    /// <summary>The modules reach each other inside the process, so they add nothing to wait for.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Readiness_depends_on_the_same_systems_as_before_the_example_modules()
    {
        await using var factory = new WebApplicationFactory<Program>();

        var ready = factory.Services.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations
            .Where(check => check.Tags.Contains(InfrastructureHealthChecks.ReadyTag))
            .Select(check => check.Name);

        await Assert.That(ready).IsEquivalentTo(["postgres", "redis", "mongo", "blob", "started"]);
    }

    private static async Task PostAsync(HttpClient client, string path, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsync(new Uri(path, UriKind.Relative), null, cancellationToken);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    private static async Task<string?> StatusAsync(HttpClient client, string resource, Guid id, CancellationToken cancellationToken)
    {
        var read = await client.GetFromJsonAsync<JsonElement>($"api/v1/{resource}/{id}", cancellationToken);
        return read.GetProperty("status").GetString();
    }

    private static async Task<Dictionary<Guid, decimal>> LinePricesAsync(HttpClient client, Guid order, CancellationToken cancellationToken)
    {
        var read = await client.GetFromJsonAsync<JsonElement>($"api/v1/orders/{order}", cancellationToken);
        return read.GetProperty("lines").EnumerateArray().ToDictionary(
            line => line.GetProperty("productId").GetGuid(),
            line => line.GetProperty("price").GetDecimal());
    }

    private static async Task EventuallyAsync(Func<Task<bool>> condition, CancellationToken cancellationToken)
    {
        var waited = Stopwatch.StartNew();
        while (!await condition())
        {
            await Assert.That(waited.Elapsed).IsLessThan(TimeSpan.FromSeconds(5))
                .Because("open orders must follow a discontinued product within five seconds");
            await Task.Delay(20, cancellationToken);
        }
    }

    private static void CountEveryModuleContext(IServiceCollection services, Dictionary<string, RoundTripCounter> counters)
    {
        var contexts = services
            .Select(descriptor => descriptor.ServiceType)
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(DbContextOptions<>))
            .Select(type => type.GenericTypeArguments[0])
            .Where(context => context.FullName!.Contains(".Modules.", StringComparison.Ordinal))
            .Distinct()
            .ToList();

        foreach (var context in contexts)
        {
            var counter = counters[context.Name] = new RoundTripCounter();
            services.AddSingleton(
                typeof(IDbContextOptionsConfiguration<>).MakeGenericType(context),
                Activator.CreateInstance(typeof(CountingOptions<>).MakeGenericType(context), counter)!);
        }
    }

    private static void ReplaceReactionWithOneThatThrows(IServiceCollection services)
    {
        var reaction = services.Single(descriptor =>
            descriptor.ImplementationInstance is ModuleEventHandlerRegistration { EventType.Name: ReactedEvent });
        var eventType = ((ModuleEventHandlerRegistration)reaction.ImplementationInstance!).EventType;
        var throwing = typeof(ThrowingReaction<>).MakeGenericType(eventType);

        services.Remove(reaction);
        services.AddTransient(throwing);
        services.AddSingleton(new ModuleEventHandlerRegistration(eventType, throwing));
    }

    private sealed class ThrowingReaction<T> : IModuleEventHandler<T>
        where T : class
    {
        public const string Message = "The reaction failed on purpose.";

        public Task HandleAsync(T moduleEvent, CancellationToken cancellationToken) =>
            throw new InvalidOperationException(Message);
    }

    /// <summary>Keeps every entry the event bus's reader logs, with the exception when there is one.</summary>
    private sealed class ReaderLog : ILogger<ModuleEventReader>
    {
        public ConcurrentQueue<string> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Enqueue($"{logLevel} {formatter(state, exception)} {exception}");
    }
}
