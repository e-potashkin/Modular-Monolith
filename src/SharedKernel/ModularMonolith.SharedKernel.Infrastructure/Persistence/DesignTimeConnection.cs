namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// The connection the EF Core tools use when they only need the model, never a server. Adding a
/// migration reads the model and writes files; it does not connect, so this never has to be real.
/// </summary>
public static class DesignTimeConnection
{
    /// <summary>A syntactically valid connection string that points at nothing.</summary>
    public const string Placeholder =
        "Host=localhost;Port=55432;Database=design_time;Username=design_time;Password=design_time";
}
