using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using ModularMonolith.SharedKernel.Api.HealthChecks;
using NSubstitute;

namespace ModularMonolith.SharedKernel.Tests.HealthChecks;

/// <summary>
/// Readiness must fail while the host is still starting, so an instance does not join the load
/// balancer before it can serve.
/// </summary>
public sealed class ApplicationStartedHealthCheckTests
{
    [Test]
    public async Task It_is_unhealthy_while_the_host_is_still_starting()
    {
        using var starting = new CancellationTokenSource();
        var check = new ApplicationStartedHealthCheck(Lifetime(starting.Token));

        var result = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        await Assert.That(result.Status).IsEqualTo(HealthStatus.Unhealthy);
    }

    [Test]
    public async Task It_is_healthy_once_the_host_has_started()
    {
        using var started = new CancellationTokenSource();
        await started.CancelAsync();
        var check = new ApplicationStartedHealthCheck(Lifetime(started.Token));

        var result = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        await Assert.That(result.Status).IsEqualTo(HealthStatus.Healthy);
    }

    private static IHostApplicationLifetime Lifetime(CancellationToken started)
    {
        var lifetime = Substitute.For<IHostApplicationLifetime>();
        lifetime.ApplicationStarted.Returns(started);

        return lifetime;
    }
}
