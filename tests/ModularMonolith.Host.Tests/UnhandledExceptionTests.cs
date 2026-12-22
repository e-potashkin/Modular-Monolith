using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Api.Controllers;
using ModularMonolith.SharedKernel.Api.ErrorHandling;

namespace ModularMonolith.Host.Tests;

/// <summary>
/// The real host's answer to an exception nobody handled: one fixed body for the caller, and the
/// exception in full for whoever reads the server's log.
/// </summary>
public sealed class UnhandledExceptionTests
{
    [Test]
    public async Task An_unhandled_exception_answers_one_fixed_body_without_its_text()
    {
        var (response, log) = await GetAsync("api/v1/faulty");

        await AssertFixedBodyAsync(response);

        // The caller is told nothing; the log is told everything.
        await Assert.That(log.Exceptions.Single().Message).IsEqualTo(FaultyController.Message);
    }

    [Test]
    public async Task A_closed_endpoint_with_no_scheme_answers_the_fixed_body_and_logs_what_is_missing()
    {
        var (response, log) = await GetAsync("api/v1/faulty/closed");

        await AssertFixedBodyAsync(response);
        await Assert.That(log.Exceptions.Single().Message).Contains("DefaultChallengeScheme");
    }

    /// <summary>
    /// The server refused the request, so the fault is the caller's: the status says so, and the
    /// log holds no error that an anonymous caller could fill it with.
    /// </summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_request_the_server_refuses_to_read_keeps_its_4xx_status_and_logs_no_error()
    {
        var (response, log) = await GetAsync("api/v1/faulty/oversized");

        await AssertFixedBodyAsync(response, HttpStatusCode.RequestEntityTooLarge);
        await Assert.That(log.Exceptions).IsEmpty();
        await Assert.That(log.Levels).IsEquivalentTo([LogLevel.Information]);
    }

    private static async Task<(HttpResponseMessage Response, ExceptionLog Log)> GetAsync(string path)
    {
        var log = new ExceptionLog();
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.AddControllers().AddApplicationPart(typeof(FaultyController).Assembly);
                services.AddSingleton<ILogger<UnhandledExceptionHandler>>(log);
            }));
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri(path, UriKind.Relative));
        await response.Content.LoadIntoBufferAsync();

        return (response, log);
    }

    private static async Task AssertFixedBodyAsync(
        HttpResponseMessage response,
        HttpStatusCode status = HttpStatusCode.InternalServerError)
    {
        await Assert.That(response.StatusCode).IsEqualTo(status);
        await Assert.That(response.Content.Headers.ContentType!.MediaType).IsEqualTo("application/problem+json");

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var fields = body.RootElement.EnumerateObject().ToDictionary(field => field.Name, field => field.Value.ToString());

        // The whole body, so a field that carried exception text would fail here.
        await Assert.That(fields).IsEquivalentTo(new Dictionary<string, string>
        {
            ["title"] = "An unexpected error occurred.",
            ["status"] = ((int)status).ToString(CultureInfo.InvariantCulture),
            ["code"] = "Server.UnexpectedFailure",
        });
    }

    private sealed class ExceptionLog : ILogger<UnhandledExceptionHandler>
    {
        private readonly List<Exception> _exceptions = [];

        public IReadOnlyList<Exception> Exceptions => _exceptions;

        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Levels.Add(logLevel);
            if (exception is not null)
            {
                _exceptions.Add(exception);
            }
        }
    }
}

/// <summary>Fails on purpose, and keeps one action on the closed default.</summary>
[Route("api/v1/faulty")]
public sealed class FaultyController : ApiController
{
    /// <summary>Text a caller must never read.</summary>
    public const string Message = "secret detail of customer 42";

    /// <summary>Throws.</summary>
    /// <returns>Never.</returns>
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Get() => throw new InvalidOperationException(Message);

    /// <summary>Fails as the server does when a body is over its size limit. The test server sets no limit.</summary>
    /// <returns>Never.</returns>
    [HttpGet("oversized")]
    [AllowAnonymous]
    public IActionResult Oversized() =>
        throw new BadHttpRequestException(Message, StatusCodes.Status413PayloadTooLarge);

    /// <summary>Inherits the closed default.</summary>
    /// <returns>An empty success, for an authenticated caller only.</returns>
    [HttpGet("closed")]
    public IActionResult Closed() => Ok();
}
