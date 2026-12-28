using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace ModularMonolith.Host.Tests;

/// <summary>The API description the host serves unless configuration turns it off.</summary>
public sealed class SwaggerTests
{
    private const string Document = "swagger/v1/swagger.json";

    [Test]
    public async Task The_document_lists_the_routes_of_every_module_by_default()
    {
        await using var factory = Host();

        using var response = await factory.CreateClient().GetAsync(new Uri(Document, UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        await Assert.That(body).Contains("/api/v1/Products");
        await Assert.That(body).Contains("/api/v1/Orders");
    }

    [Test]
    public async Task The_page_is_served_by_default()
    {
        await using var factory = Host();

        using var response = await factory.CreateClient().GetAsync(new Uri("swagger/index.html", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments("catalog", "/api/v1/Products", "/api/v1/Orders")]
    [Arguments("orders", "/api/v1/Orders", "/api/v1/Products")]
    public async Task Each_module_has_a_document_of_its_own_routes(string module, string own, string other)
    {
        await using var factory = Host();

        using var response = await factory.CreateClient()
            .GetAsync(new Uri($"swagger/{module}/swagger.json", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        await Assert.That(body).Contains(own);
        await Assert.That(body).DoesNotContain(other);
    }

    [Test]
    public async Task The_page_opens_on_all_modules_and_then_offers_each_one()
    {
        await using var factory = Host();

        var script = await factory.CreateClient().GetStringAsync(new Uri("swagger/index.js", UriKind.Relative));

        var catalog = script.IndexOf("catalog/swagger.json", StringComparison.Ordinal);
        var orders = script.IndexOf("orders/swagger.json", StringComparison.Ordinal);
        var all = script.IndexOf("v1/swagger.json", StringComparison.Ordinal);

        // The page opens on the first document it is given.
        await Assert.That(all).IsGreaterThanOrEqualTo(0);
        await Assert.That(catalog).IsGreaterThan(all);
        await Assert.That(orders).IsGreaterThan(catalog);
        await Assert.That(script).Contains("All modules");
    }

    [Test]
    public async Task Nothing_is_served_when_configuration_turns_it_off()
    {
        await using var factory = Host(enabled: false);

        using var response = await factory.CreateClient().GetAsync(new Uri(Document, UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    // Production, so that appsettings.Development.json does not answer for the default.
    private static WebApplicationFactory<Program> Host(bool? enabled = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);

            if (enabled is false)
            {
                builder.UseSetting("Swagger:Enabled", "false");
            }
        });
}
