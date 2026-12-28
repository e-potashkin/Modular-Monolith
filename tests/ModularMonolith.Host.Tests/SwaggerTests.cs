using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace ModularMonolith.Host.Tests;

/// <summary>The API description the host serves, only when configuration turns it on.</summary>
public sealed class SwaggerTests
{
    private const string Document = "swagger/v1/swagger.json";

    [Test]
    public async Task The_document_lists_the_routes_of_every_module_when_enabled()
    {
        await using var factory = Host(enabled: true);

        using var response = await factory.CreateClient().GetAsync(new Uri(Document, UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        await Assert.That(body).Contains("/api/v1/Products");
        await Assert.That(body).Contains("/api/v1/Orders");
    }

    [Test]
    public async Task The_page_is_served_when_enabled()
    {
        await using var factory = Host(enabled: true);

        using var response = await factory.CreateClient().GetAsync(new Uri("swagger/index.html", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Nothing_is_served_unless_configuration_enables_it()
    {
        await using var factory = Host(enabled: false);

        using var response = await factory.CreateClient().GetAsync(new Uri(Document, UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    // Production, so that appsettings.Development.json does not answer for the default.
    private static WebApplicationFactory<Program> Host(bool enabled) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);

            if (enabled)
            {
                builder.UseSetting("Swagger:Enabled", "true");
            }
        });
}
