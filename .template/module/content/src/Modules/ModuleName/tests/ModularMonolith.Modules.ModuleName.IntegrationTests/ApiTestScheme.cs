// SAMPLE: delete this file when you build your own module.
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ModularMonolith.Modules.ModuleName.IntegrationTests;

/// <summary>Options for <see cref="ApiTestScheme"/>. It has none of its own.</summary>
internal sealed class ApiTestSchemeOptions : AuthenticationSchemeOptions;

/// <summary>
/// Stands in for the authentication scheme a deployment supplies, so the end-to-end test can call
/// the operation as an authenticated caller. It belongs to the tests; the skeleton still chooses
/// no scheme.
/// </summary>
internal sealed class ApiTestScheme(
    IOptionsMonitor<ApiTestSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<ApiTestSchemeOptions>(options, logger, encoder)
{
    /// <summary>The scheme's name.</summary>
    public const string Name = "Test";

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "test-caller")], Name);

        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Name)));
    }
}
