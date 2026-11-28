using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.Host.Tests;

/// <summary>Boots the host with a trivial module of its own, because a host with no module refuses to serve.</summary>
internal sealed class SmokeTestFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IModule>(new SmokeTestModule());

            // The module is registered after AddModules has run, so its controllers were never
            // added as an application part. Add this assembly's, or they do not route.
            services.AddControllers().AddApplicationPart(typeof(SmokeTestFactory).Assembly);
        });
}
