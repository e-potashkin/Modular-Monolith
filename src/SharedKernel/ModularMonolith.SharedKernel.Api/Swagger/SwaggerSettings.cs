namespace ModularMonolith.SharedKernel.Api.Swagger;

/// <summary>Settings of the API description, read from the <c>Swagger</c> configuration section.</summary>
public sealed class SwaggerSettings
{
    /// <summary>The configuration section these settings bind to.</summary>
    public const string SectionName = "Swagger";

    /// <summary>
    /// Gets a value indicating whether the host serves the description and its page. On unless
    /// configuration turns it off. Both are served ahead of authorization and tell a caller every
    /// route, so a service open to callers you do not trust turns it off.
    /// </summary>
    public bool Enabled { get; init; } = true;
}
