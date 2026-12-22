using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Catalog.Api;
using ModularMonolith.Modules.Catalog.Api.Controllers.V1;
using ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;
using ModularMonolith.Modules.Catalog.Application.Persistence;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.SharedKernel.Api.ErrorHandling;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Application.Persistence;
using NSubstitute;

namespace ModularMonolith.Modules.Catalog.ApiTests;

/// <summary>
/// Hosts this module's endpoints in memory, and nothing else. The host project stays out, so the
/// module's solution filter still excludes it. Persistence is substituted: these tests prove the
/// route, the authorization posture, validation and the error rendering. The integration tests
/// prove the stored row.
/// </summary>
internal sealed class CatalogApiHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private CatalogApiHost(WebApplication app, HttpClient client, IRepository<Product> repository, ICatalogUnitOfWork unitOfWork)
    {
        _app = app;
        Client = client;
        Repository = repository;
        UnitOfWork = unitOfWork;
    }

    /// <summary>Calls the module's endpoints.</summary>
    public HttpClient Client { get; }

    /// <summary>The substitute the handler stores through.</summary>
    public IRepository<Product> Repository { get; }

    /// <summary>The substitute the handlers commit through.</summary>
    public ICatalogUnitOfWork UnitOfWork { get; }

    /// <summary>Starts the module in memory.</summary>
    /// <param name="withAuthenticationScheme">
    /// True registers a scheme that authenticates every caller, standing in for the scheme a
    /// deployment supplies. False leaves the skeleton's posture: authentication services, no scheme.
    /// </param>
    /// <param name="configureServices">
    /// Runs last, so a test can replace a registration, for instance the sender, to see how the
    /// controller renders an error the real handlers cannot be made to produce.
    /// </param>
    /// <returns>The started host.</returns>
    public static async Task<CatalogApiHost> StartAsync(
        bool withAuthenticationScheme,
        Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();

        var repository = Substitute.For<IRepository<Product>>();

        builder.Services.AddSharedApplication(typeof(AddProductCommand).Assembly);
        builder.Services.AddScoped(_ => repository);
        var unitOfWork = Substitute.For<ICatalogUnitOfWork>();
        builder.Services.AddScoped(_ => unitOfWork);
        builder.Services.AddApi();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(ProductsController).Assembly)
            .AddApplicationPart(typeof(CatalogApiHost).Assembly);

        var authentication = builder.Services.AddAuthentication(EveryCallerScheme.Name);
        if (withAuthenticationScheme)
        {
            authentication.AddScheme<EveryCallerSchemeOptions, EveryCallerScheme>(EveryCallerScheme.Name, null);
        }

        builder.Services.AddAuthorization();
        builder.Services.AddUnhandledExceptionHandler();
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();

        try
        {
            app.UseExceptionHandler();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();

            await app.StartAsync();

            return new CatalogApiHost(app, app.GetTestClient(), repository, unitOfWork);
        }
        catch
        {
            // The host is only owned by CatalogApiHost once it is constructed. Without this, a
            // failed start leaks the built host and its test server, one per failing test.
            await app.DisposeAsync();
            throw;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}
