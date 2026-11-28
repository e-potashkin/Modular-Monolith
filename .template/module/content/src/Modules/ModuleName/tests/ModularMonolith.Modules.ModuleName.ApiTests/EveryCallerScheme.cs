// SAMPLE: delete this file when you build your own module.
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ModularMonolith.Modules.ModuleName.ApiTests;

/// <summary>Options for <see cref="EveryCallerScheme"/>. It has none of its own.</summary>
internal sealed class EveryCallerSchemeOptions : AuthenticationSchemeOptions;

/// <summary>
/// Stands in for the authentication scheme a deployment supplies. It authenticates every caller,
/// so a test can show the difference between "no scheme is configured" and "a caller is signed in".
/// It belongs to the tests; the skeleton still chooses no scheme.
/// </summary>
internal sealed class EveryCallerScheme(
    IOptionsMonitor<EveryCallerSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<EveryCallerSchemeOptions>(options, logger, encoder)
{
    /// <summary>The scheme's name.</summary>
    public const string Name = "Test";

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "test-caller")], Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Name);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
