using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using ModularMonolith.SharedKernel.Api.Swagger;

namespace ModularMonolith.SharedKernel.Api;

/// <summary>Registers what the shared presentation layer adds to a host.</summary>
public static class DependencyInjection
{
    private const string DocumentName = "v1";

    extension(IServiceCollection services)
    {
        /// <summary>Registers the API description and the settings that switch it.</summary>
        /// <param name="title">The API title.</param>
        /// <param name="description">The API description.</param>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddSwagger(string title, string description)
        {
            ArgumentNullException.ThrowIfNull(services);

            services.AddOptions<SwaggerSettings>().BindConfiguration(SwaggerSettings.SectionName);

            return services.AddSwaggerGen(options =>
            {
                // Two modules may each name a type OrderResponse, and one document holds both.
                options.CustomSchemaIds(SchemaIdFor);

                options.SwaggerDoc(DocumentName, new OpenApiInfo
                {
                    Version = DocumentName,
                    Title = title,
                    Description = description,
                });
            });
        }
    }

    // The namespace-qualified name, with generic arguments spelled out. Only letters, digits, '.',
    // '_' and '-' may name a schema.
    private static string SchemaIdFor(Type type)
    {
        if (type.IsArray)
        {
            return $"{SchemaIdFor(type.GetElementType()!)}Array";
        }

        if (!type.IsGenericType)
        {
            return type.FullName!.Replace('+', '-');
        }

        var definition = type.GetGenericTypeDefinition().FullName!;
        var name = definition[..definition.IndexOf('`', StringComparison.Ordinal)].Replace('+', '-');

        return $"{name}Of{string.Join("And", type.GetGenericArguments().Select(SchemaIdFor))}";
    }
}
