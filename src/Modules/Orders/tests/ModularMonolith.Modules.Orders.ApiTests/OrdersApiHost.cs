using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MockQueryable;
using ModularMonolith.Modules.Orders.Api;
using ModularMonolith.Modules.Orders.Api.Controllers.V1;
using ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.SharedKernel.Api.ErrorHandling;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using NSubstitute;

namespace ModularMonolith.Modules.Orders.ApiTests;

/// <summary>
/// Hosts this module's endpoints in memory, and nothing else. The host project stays out, so the
/// module's solution filter still excludes it. Persistence is substituted: these tests prove the
/// route, the authorization posture, validation and the error rendering. The integration tests
/// prove the stored row.
/// </summary>
internal sealed class OrdersApiHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private OrdersApiHost(WebApplication app, HttpClient client, IRepository<Order> repository, IUnitOfWork unitOfWork)
    {
        _app = app;
        Client = client;
        Repository = repository;
        UnitOfWork = unitOfWork;
    }

    /// <summary>Calls the module's endpoints.</summary>
    public HttpClient Client { get; }

    /// <summary>The substitute the handler stores through.</summary>
    public IRepository<Order> Repository { get; }

    /// <summary>The substitute the handlers commit through.</summary>
    public IUnitOfWork UnitOfWork { get; }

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
    public static async Task<OrdersApiHost> StartAsync(
        bool withAuthenticationScheme,
        Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();

        var repository = Substitute.For<IRepository<Order>>();

        // The handler checks for the reference first, through a tracking read, and no order holds
        // it. The untracked queryable is the read side's; both are stubbed so either path works.
        repository.GetQueryable().Returns(_ => Array.Empty<Order>().BuildMock());
        repository.GetTrackingQueryable().Returns(_ => Array.Empty<Order>().BuildMock());

        builder.Services.AddSharedApplication(typeof(PlaceOrderCommand).Assembly);
        builder.Services.AddScoped(_ => repository);
        var unitOfWork = Substitute.For<IUnitOfWork>();
        builder.Services.AddScoped(_ => unitOfWork);
        builder.Services.AddScoped<DomainEventDispatchResult>();
        builder.Services.AddScoped<IDomainEventDispatchResult>(provider =>
            provider.GetRequiredService<DomainEventDispatchResult>());
        builder.Services.AddApi();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(OrdersController).Assembly)
            .AddApplicationPart(typeof(OrdersApiHost).Assembly);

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

            return new OrdersApiHost(app, app.GetTestClient(), repository, unitOfWork);
        }
        catch
        {
            // The host is only owned by OrdersApiHost once it is constructed. Without this, a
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
