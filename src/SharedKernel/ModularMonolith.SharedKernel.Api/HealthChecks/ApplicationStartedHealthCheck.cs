using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace ModularMonolith.SharedKernel.Api.HealthChecks;

/// <summary>Reports unhealthy until the host has finished starting.</summary>
/// <remarks>
/// Tagged ready, so it gates the readiness endpoint. Without it readiness resolves to the checks
/// registered so far, which map to 200, and an instance joins the load balancer before it can
/// serve. This check only fails during boot, so a shared dependency outage cannot take every
/// replica out of rotation at once.
/// </remarks>
/// <param name="applicationLifetime">Signals when the host has started.</param>
public sealed class ApplicationStartedHealthCheck(IHostApplicationLifetime applicationLifetime) : IHealthCheck
{
    /// <inheritdoc />
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(
            applicationLifetime.ApplicationStarted.IsCancellationRequested
                ? HealthCheckResult.Healthy("Application has started.")
                : HealthCheckResult.Unhealthy("Application is still starting."));
}
