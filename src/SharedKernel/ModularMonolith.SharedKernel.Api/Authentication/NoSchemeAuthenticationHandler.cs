using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ModularMonolith.SharedKernel.Api.Authentication;

/// <summary>
/// The placeholder scheme the skeleton registers because it chooses none of its own.
/// </summary>
/// <remarks>
/// It authenticates nobody. Its only job is to make an unauthenticated request fail as a 401
/// rather than a 500: with no scheme registered at all, <c>[Authorize]</c> has nothing to
/// challenge with and throws. A deployment that supplies a real scheme replaces this one, and
/// nothing else has to change.
/// </remarks>
/// <param name="options">The scheme options.</param>
/// <param name="logger">The logger factory for the handler.</param>
/// <param name="encoder">The URL encoder.</param>
public sealed class NoSchemeAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>The name this scheme is registered under.</summary>
    public const string SchemeName = "None";

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Not a failure: a failure is an identity that was offered and rejected. Nothing was
        // offered, so the request is simply anonymous and [Authorize] challenges it.
        return Task.FromResult(AuthenticateResult.NoResult());
    }
}
