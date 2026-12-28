using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Api.Swagger;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ModularMonolith.SharedKernel.Api;

/// <summary>Registers what the shared presentation layer adds to a host.</summary>
public static class DependencyInjection
{
    private const string AllModules = "v1";

    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers the API description and the settings that switch it: one document for each
        /// module, named by its schema, and one for all of them.
        /// </summary>
        /// <param name="title">The API title.</param>
        /// <param name="description">The API description.</param>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddSwagger(string title, string description)
        {
            ArgumentNullException.ThrowIfNull(services);

            services.AddOptions<SwaggerSettings>().BindConfiguration(SwaggerSettings.SectionName);

            // The documents follow the registered modules, so a new module needs no line here.
            services.AddOptions<SwaggerGenOptions>().Configure<IEnumerable<IModule>>((options, modules) =>
            {
                var bySchema = modules.ToDictionary(module => module.Schema, StringComparer.Ordinal);

                foreach (var module in bySchema.Values)
                {
                    options.SwaggerDoc(module.Schema, Info($"{title} - {module.Name}", description));
                }

                options.SwaggerDoc(AllModules, Info(title, description));
                options.DocInclusionPredicate((document, action) =>
                    document == AllModules || Belongs(action, bySchema[document]));
            });

            // Two modules may each name a type OrderResponse, and one document holds both.
            return services.AddSwaggerGen(options => options.CustomSchemaIds(SchemaIdFor));
        }
    }

    extension(WebApplication app)
    {
        /// <summary>
        /// Serves the documents and the page that offers them, unless <see cref="SwaggerSettings"/>
        /// turns that off.
        /// </summary>
        /// <returns>The same application, for chaining.</returns>
        public WebApplication UseSwaggerWhenEnabled()
        {
            ArgumentNullException.ThrowIfNull(app);

            if (!app.Services.GetRequiredService<IOptions<SwaggerSettings>>().Value.Enabled)
            {
                return app;
            }

            app.UseSwagger();
            app.UseSwaggerUI(options =>
            {
                // The page opens on the first one. Relative addresses keep a path base working.
                options.SwaggerEndpoint($"{AllModules}/swagger.json", "All modules");
                foreach (var module in app.Services.GetServices<IModule>())
                {
                    options.SwaggerEndpoint($"{module.Schema}/swagger.json", module.Name);
                }
            });

            return app;
        }
    }

    private static OpenApiInfo Info(string title, string description) =>
        new() { Version = AllModules, Title = title, Description = description };

    private static bool Belongs(ApiDescription action, IModule module) =>
        action.ActionDescriptor is ControllerActionDescriptor controller
        && controller.ControllerTypeInfo.Assembly == module.PresentationAssembly;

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
