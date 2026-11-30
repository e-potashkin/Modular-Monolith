// SAMPLE: delete this file when you build your own module.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModularMonolith.Modules.ModuleName.Api;
using ModularMonolith.Modules.ModuleName.Api.Controllers.V1;
using ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;
using NSubstitute;
using Aggregate = global::ModularMonolith.Modules.ModuleName.Domain.Entities.EntityName;

namespace ModularMonolith.Modules.ModuleName.ApiTests;

/// <summary>
/// Hosts this module's endpoints in memory, and nothing else. The host project stays out, so the
/// module's solution filter still excludes it. Persistence is substituted: these tests prove the
/// route, the authorization posture, validation and the error rendering. The integration tests
/// prove the stored row.
/// </summary>
internal sealed class ModuleNameApiHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private ModuleNameApiHost(WebApplication app, HttpClient client, IRepository<Aggregate> repository)
    {
        _app = app;
        Client = client;
        Repository = repository;
    }

    /// <summary>Calls the module's endpoints.</summary>
    public HttpClient Client { get; }

    /// <summary>The substitute the handler stores through.</summary>
    public IRepository<Aggregate> Repository { get; }

    /// <summary>Starts the module in memory.</summary>
    /// <param name="withAuthenticationScheme">
    /// True registers a scheme that authenticates every caller, standing in for the scheme a
    /// deployment supplies. False leaves the skeleton's posture: authentication services, no scheme.
    /// </param>
    /// <returns>The started host.</returns>
    public static async Task<ModuleNameApiHost> StartAsync(bool withAuthenticationScheme)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();

        var repository = Substitute.For<IRepository<Aggregate>>();

        builder.Services.AddSharedApplication(typeof(PlaceEntityNameCommand).Assembly);
        builder.Services.AddScoped(_ => repository);
        builder.Services.AddScoped(_ => Substitute.For<IUnitOfWork>());

        // The handler reads this to learn whether a post-commit event handler failed (R7). No
        // real dispatcher runs here, so nothing ever fails and the route is what is under test.
        builder.Services.AddScoped<IDomainEventDispatchResult>(_ => new NoDispatchFailures());
        builder.Services.AddApi();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(ModuleNameController).Assembly)
            .AddApplicationPart(typeof(ModuleNameApiHost).Assembly);

        var authentication = builder.Services.AddAuthentication(EveryCallerScheme.Name);
        if (withAuthenticationScheme)
        {
            authentication.AddScheme<EveryCallerSchemeOptions, EveryCallerScheme>(EveryCallerScheme.Name, null);
        }

        builder.Services.AddAuthorization();

        var app = builder.Build();

        try
        {
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();

            await app.StartAsync();

            return new ModuleNameApiHost(app, app.GetTestClient(), repository);
        }
        catch
        {
            // The host is only owned by ModuleNameApiHost once it is constructed. Without this, a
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

/// <summary>A dispatch outcome with nothing to report: this host runs no real dispatcher.</summary>
internal sealed class NoDispatchFailures : IDomainEventDispatchResult
{
    public int Succeeded => 0;

    public IReadOnlyList<DomainEventHandlerFailure> Failures => [];
}
