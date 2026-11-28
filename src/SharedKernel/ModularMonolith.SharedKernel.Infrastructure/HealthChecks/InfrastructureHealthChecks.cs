using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

namespace ModularMonolith.SharedKernel.Infrastructure.HealthChecks;

/// <summary>
/// Registers one health check per external system the service depends on. Each check is tagged
/// so a readiness probe can require all of them while a liveness probe requires none.
/// </summary>
public static class InfrastructureHealthChecks
{
    /// <summary>The tag every external-dependency check carries.</summary>
    public const string ReadyTag = "ready";

    extension(IServiceCollection services)
    {
        /// <summary>
        /// Adds the checks for PostgreSQL, RabbitMQ, Redis, MongoDB and blob storage. A dependency
        /// with no connection string configured is skipped rather than reported unhealthy, so a
        /// service that does not use one of them still starts.
        /// </summary>
        /// <param name="configuration">The application configuration holding the connection strings.</param>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddInfrastructureHealthChecks(IConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configuration);

            var builder = services.AddHealthChecks();
            string[] tags = [ReadyTag];

            if (configuration.GetConnectionString(ModuleDataAccess.ConnectionName) is { Length: > 0 } postgres)
            {
                builder.AddNpgSql(postgres, name: "postgres", tags: tags);
            }

            if (configuration.GetConnectionString("RabbitMq") is { Length: > 0 } rabbit)
            {
                builder.AddRabbitMQ(
                    _ => new RabbitMQ.Client.ConnectionFactory { Uri = new Uri(rabbit) }
                        .CreateConnectionAsync()
                        .GetAwaiter()
                        .GetResult(),
                    name: "rabbitmq",
                    tags: tags);
            }

            if (configuration.GetConnectionString("Redis") is { Length: > 0 } redis)
            {
                builder.AddRedis(redis, name: "redis", tags: tags);
            }

            if (configuration.GetConnectionString("Mongo") is { Length: > 0 } mongo)
            {
                builder.AddMongoDb(_ => new MongoDB.Driver.MongoClient(mongo), name: "mongo", tags: tags);
            }

            if (configuration.GetConnectionString("BlobStorage") is { Length: > 0 } blob)
            {
                builder.AddAzureBlobStorage(
                    _ => new Azure.Storage.Blobs.BlobServiceClient(blob),
                    (Action<global::HealthChecks.AzureStorage.AzureBlobStorageHealthCheckOptions>?)null,
                    "blob",
                    null,
                    tags,
                    null);
            }

            return services;
        }
    }
}
