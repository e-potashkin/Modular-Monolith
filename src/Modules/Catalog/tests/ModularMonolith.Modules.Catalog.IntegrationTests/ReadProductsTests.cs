using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ModularMonolith.Contracts.Catalog.Responses;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.TestUtilities;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

/// <summary>AC-05 and AC-05b: reading one product and listing a page, over HTTP against stored rows.</summary>
[NotInParallel(nameof(CatalogDatabase))]
public sealed class ReadProductsTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await CatalogDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task One_product_is_shown_with_its_status(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var active = ProductFixtures.Active();
        var discontinued = ProductFixtures.Discontinued();
        await ProductFixtures.StoreAsync(cancellationToken, active, discontinued);
        await using var host = await CatalogHttpHost.StartAsync();

        await Assert.That(await host.Client.GetFromJsonAsync<ProductResponse>($"api/v1/products/{active.Id}", cancellationToken))
            .IsEqualTo(new ProductResponse(active.Id, "Product 0001", 19.99m, "active"));
        await Assert.That(await host.Client.GetFromJsonAsync<ProductResponse>($"api/v1/products/{discontinued.Id}", cancellationToken))
            .IsEqualTo(new ProductResponse(discontinued.Id, "Product 0002", 5m, "discontinued"));
    }

    /// <summary>
    /// The field names <c>openapi.yaml</c> publishes, read as text. Every other test reads the same
    /// records the service writes, so a renamed field would pass all of them.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task The_answers_carry_exactly_the_fields_the_contract_names(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        await using var host = await CatalogHttpHost.StartAsync();

        using var response = await host.Client.PostAsJsonAsync(
            "api/v1/products", new { name = "Product 0001", price = 19.99m }, cancellationToken);
        var added = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var product = await host.Client.GetFromJsonAsync<JsonElement>($"api/v1/products/{added.GetProperty("id").GetGuid()}", cancellationToken);
        var page = await host.Client.GetFromJsonAsync<JsonElement>("api/v1/products", cancellationToken);

        await Assert.That(FieldsOf(added)).IsEquivalentTo(["id"]);
        await Assert.That(FieldsOf(product)).IsEquivalentTo(["id", "name", "price", "status"]);
        await Assert.That(FieldsOf(page)).IsEquivalentTo(["items", "total"]);
        await Assert.That(FieldsOf(page.GetProperty("items")[0])).IsEquivalentTo(["id", "name", "price", "status"]);
        await Assert.That(product.GetProperty("price").ValueKind).IsEqualTo(JsonValueKind.Number);
        await Assert.That(product.GetProperty("status").GetString()).IsEqualTo("active");
    }

    [Test]
    public async Task A_product_the_catalog_does_not_hold_answers_404(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        await using var host = await CatalogHttpHost.StartAsync();

        var response = await host.Client.GetAsync($"api/v1/products/{Guid.CreateVersion7()}", cancellationToken);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(body.GetProperty("code").GetString()).IsEqualTo("Catalog.ProductNotFound");
    }

    [Test]
    public async Task Pages_follow_the_order_by_name_and_carry_the_total(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        Product[] products = [.. ProductFixtures.Many(6), ProductFixtures.Discontinued("Product 0007")];

        // Stored backwards, so the answer cannot be the insertion order.
        await ProductFixtures.StoreAsync(cancellationToken, [.. products.Reverse()]);
        await using var host = await CatalogHttpHost.StartAsync();

        var first = await ListAsync(host, "?page=1&pageSize=4", cancellationToken);
        var second = await ListAsync(host, "?page=2&pageSize=4", cancellationToken);

        await Assert.That(first.Items.Concat(second.Items).Select(item => item.Id).SequenceEqual(products.Select(product => product.Id)))
            .IsTrue();
        await Assert.That(first.Items.Count).IsEqualTo(4);
        await Assert.That(first.Total).IsEqualTo(7);
        await Assert.That(second.Total).IsEqualTo(7);
        await Assert.That(second.Items.Last().Status).IsEqualTo("discontinued");
    }

    [Test]
    public async Task Products_that_share_a_name_are_ordered_by_identifier(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        Product[] products = [.. Enumerable.Range(0, 5).Select(_ => ProductFixtures.Active("Same name"))];
        await ProductFixtures.StoreAsync(cancellationToken, [.. products.Reverse()]);
        await using var host = await CatalogHttpHost.StartAsync();

        var ids = new List<Guid>();
        for (var page = 1; page <= 5; page++)
        {
            ids.AddRange((await ListAsync(host, $"?page={page}&pageSize=1", cancellationToken)).Items.Select(item => item.Id));
        }

        // PostgreSQL compares a uuid by its bytes, which is the order of its text form.
        await Assert.That(ids.SequenceEqual(products.Select(product => product.Id).OrderBy(id => id.ToString(), StringComparer.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task A_caller_that_names_no_page_size_gets_twenty(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        await ProductFixtures.StoreAsync(cancellationToken, ProductFixtures.Many(21));
        await using var host = await CatalogHttpHost.StartAsync();

        var page = await ListAsync(host, string.Empty, cancellationToken);

        await Assert.That(page.Items.Count).IsEqualTo(20);
        await Assert.That(page.Items.First().Name).IsEqualTo("Product 0001");
        await Assert.That(page.Total).IsEqualTo(21);
    }

    /// <summary>The largest page number too: its offset does not fit an <c>int</c>.</summary>
    /// <param name="number">A page number past the last page.</param>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments(2)]
    [Arguments(int.MaxValue)]
    public async Task A_page_past_the_last_one_is_empty_with_the_same_total(int number, CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        await ProductFixtures.StoreAsync(cancellationToken, ProductFixtures.Many(3));
        await using var host = await CatalogHttpHost.StartAsync();

        var page = await ListAsync(host, $"?page={number}&pageSize=100", cancellationToken);

        await Assert.That(page.Items).IsEmpty();
        await Assert.That(page.Total).IsEqualTo(3);
    }

    [Test]
    [Arguments("?page=0", "Page", "A page number must be at least 1.")]
    [Arguments("?pageSize=0", "PageSize", "A page size must be between 1 and 100.")]
    [Arguments("?pageSize=101", "PageSize", "A page size must be between 1 and 100.")]
    public async Task A_page_out_of_bounds_answers_400_saying_what_it_must_be_and_reads_nothing(
        string query,
        string field,
        string message,
        CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var counter = new RoundTripCounter();
        await using var host = await CatalogHttpHost.StartAsync(CountingOptions<CatalogDbContext>.Register(counter));

        var response = await host.Client.GetAsync($"api/v1/products{query}", cancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(cancellationToken);

        await Assert.That(counter.RoundTrips).IsEqualTo(0);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(problem!.Errors.Single().Key).IsEqualTo(field);
        await Assert.That(problem.Errors[field]).IsEquivalentTo([message]);
    }

    /// <summary>A query promises that nothing changed, however often it runs. <c>xmin</c> moves on any write to a row.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Reading_changes_nothing_however_often_it_runs(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var product = ProductFixtures.Active();
        await ProductFixtures.StoreAsync(cancellationToken, product, ProductFixtures.Discontinued());
        await using var host = await CatalogHttpHost.StartAsync();
        var before = await CatalogDatabase.RowVersionsAsync(cancellationToken);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await host.Client.GetFromJsonAsync<ProductResponse>($"api/v1/products/{product.Id}", cancellationToken);
            await ListAsync(host, string.Empty, cancellationToken);
        }

        await Assert.That(await CatalogDatabase.RowVersionsAsync(cancellationToken)).IsEquivalentTo(before);
    }

    private static string[] FieldsOf(JsonElement body) => [.. body.EnumerateObject().Select(field => field.Name)];

    private static async Task<ProductPageResponse> ListAsync(CatalogHttpHost host, string query, CancellationToken cancellationToken) =>
        (await host.Client.GetFromJsonAsync<ProductPageResponse>($"api/v1/products{query}", cancellationToken))!;
}
