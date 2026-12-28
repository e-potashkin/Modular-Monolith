using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Api.Controllers;
using ModularMonolith.SharedKernel.Api.ErrorHandling;

namespace ModularMonolith.Modules.Orders.ApiTests;

/// <summary>
/// The posture `security.md` states, proven rather than reflected over: an endpoint on the shared
/// base controller requires an authenticated caller, and a deployment that supplies no
/// authentication scheme gets a service whose endpoints cannot be satisfied — the request answers
/// 500 rather than 401, because `[Authorize]` has nothing to challenge with, and the log names what
/// is missing. That is the safe direction to fail, and it is deliberate.
///
/// The Orders endpoints cannot show this: they opt out with [AllowAnonymous], which is why they
/// are callable, and a decision keeps it that way — an example nobody can call teaches nothing. This
/// controller does not opt out, so it stands for every endpoint a module author writes.
/// </summary>
public sealed class ClosedByDefaultTests
{
    [Test]
    public async Task An_endpoint_that_does_not_opt_out_fails_when_no_scheme_is_configured()
    {
        var log = new ExceptionLog();
        await using var host = await OrdersApiHost.StartAsync(
            withAuthenticationScheme: false,
            services => services.AddSingleton<ILogger<UnhandledExceptionHandler>>(log));

        var response = await host.Client.GetAsync("api/v1/closed");

        // It fails rather than answering 401, and that is deliberate: a 401 would read as a
        // rejected token, where the truth is that the deployment configured no scheme at all.
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains(UnhandledExceptionHandler.Code);

        // The caller is not told what is missing. The server's log is.
        await Assert.That(log.Exceptions.Single().Message).Contains("DefaultChallengeScheme");
    }

    [Test]
    public async Task An_endpoint_that_does_not_opt_out_answers_once_a_scheme_is_supplied()
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: true);

        var response = await host.Client.GetAsync("api/v1/closed");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }
}

/// <summary>
/// An endpoint that inherits the closed default, standing in for one a module author writes. It
/// carries no <see cref="Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute"/>.
/// </summary>
[Route("api/v1/closed")]
public sealed class ClosedController : ApiController
{
    /// <summary>Answers an authenticated caller.</summary>
    /// <returns>An empty success.</returns>
    [HttpGet]
    public IActionResult Get() => Ok();
}

/// <summary>Keeps the exceptions the unhandled-exception handler logged.</summary>
internal sealed class ExceptionLog : ILogger<UnhandledExceptionHandler>
{
    private readonly List<Exception> _exceptions = [];

    /// <summary>What was logged, in order.</summary>
    public IReadOnlyList<Exception> Exceptions => _exceptions;

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc />
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (exception is not null)
        {
            _exceptions.Add(exception);
        }
    }
}
