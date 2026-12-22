using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ModularMonolith.SharedKernel.Api.ErrorHandling;

/// <summary>
/// Answers every exception nobody handled with one fixed body, and logs the exception in full on
/// the server. The caller learns that the request failed and nothing else: an exception message can
/// carry caller input or a detail of the deployment.
/// <para>
/// A failed domain-event dispatch arrives here too. The change that raised the event is already
/// stored, so this answer does not mean that nothing happened.
/// </para>
/// <para>
/// A request the server refuses to read, such as a body over the size limit, is the caller's fault.
/// It keeps its own 4xx status and logs no error, so a caller cannot fill the error log with it.
/// </para>
/// </summary>
/// <param name="logger">Records the exception.</param>
public sealed class UnhandledExceptionHandler(ILogger<UnhandledExceptionHandler> logger) : IExceptionHandler
{
    /// <summary>The code every unhandled exception is answered with.</summary>
    public const string Code = "Server.UnexpectedFailure";

    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var status = StatusCodes.Status500InternalServerError;
        if (exception is BadHttpRequestException refused)
        {
            status = refused.StatusCode;
            UnhandledExceptionHandlerLogMessages.RequestRefused(logger, status);
        }
        else
        {
            UnhandledExceptionHandlerLogMessages.UnhandledException(logger, exception);
        }

        var problem = new ProblemDetails
        {
            Title = "An unexpected error occurred.",
            Status = status,
            Extensions = { ["code"] = Code },
        };

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json",
            cancellationToken).ConfigureAwait(false);

        return true;
    }
}
