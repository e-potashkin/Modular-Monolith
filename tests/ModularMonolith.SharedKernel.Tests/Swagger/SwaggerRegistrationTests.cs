using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModularMonolith.SharedKernel.Api;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ModularMonolith.SharedKernel.Tests.Swagger;

/// <summary>Two modules may name a wire type the same, and one document holds both.</summary>
public sealed class SwaggerRegistrationTests
{
    [Test]
    [Arguments(typeof(Sales.OrderResponse), typeof(Billing.OrderResponse))]
    [Arguments(typeof(Page<Sales.OrderResponse>), typeof(Page<Billing.OrderResponse>))]
    [Arguments(typeof(Page<Sales.OrderResponse[]>), typeof(Page<Billing.OrderResponse[]>))]
    public async Task Types_that_share_a_name_get_different_schema_ids(Type first, Type second)
    {
        var schemaId = SchemaIdSelector();

        await Assert.That(schemaId(first)).IsNotEqualTo(schemaId(second));
        await Assert.That(schemaId(first)).Matches("^[a-zA-Z0-9._-]+$");
    }

    private static Func<Type, string> SchemaIdSelector()
    {
        using var provider = new ServiceCollection()
            .AddSwagger(title: "Title", description: "Description")
            .BuildServiceProvider();

        return provider.GetRequiredService<IOptions<SwaggerGenOptions>>().Value.SchemaGeneratorOptions.SchemaIdSelector;
    }

    private sealed record Page<T>(T Items);

    private static class Sales
    {
        internal sealed record OrderResponse;
    }

    private static class Billing
    {
        internal sealed record OrderResponse;
    }
}
