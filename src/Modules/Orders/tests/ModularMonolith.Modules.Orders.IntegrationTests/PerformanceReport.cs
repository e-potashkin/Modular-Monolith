namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Where the measured figures go so a person can read them after a build.
///
/// Not the console: the test platform hides a passing test's output, so a figure written there is
/// published only when the test fails, which is precisely when it is not wanted. The report is a
/// file under <c>TestResults/</c>, which the automated build already uploads as an artifact.
/// </summary>
internal static class PerformanceReport
{
    /// <summary>Where the report is written, relative to the repository root.</summary>
    public const string RelativePath = "TestResults/orders-performance.md";

    private static readonly Lock Gate = new();

    /// <summary>Starts each run from an empty report, so no figure is read from the last one.</summary>
    [Before(Assembly)]
    public static void Clear() => File.Delete(Path);

    /// <summary>The report's absolute path.</summary>
    public static string Path => System.IO.Path.Combine(RepositoryRoot(), RelativePath);

    /// <summary>
    /// Publishes one figure. A figure outside its budget is still published and still green:
    /// these run on hardware this repository does not control, where a number moves for reasons
    /// unrelated to the change under test (spec §6). The budgets are for a person to review.
    /// </summary>
    /// <param name="figure">What was measured.</param>
    /// <param name="measured">The figure, with its unit.</param>
    /// <param name="budget">The budget spec §6 sets for it.</param>
    /// <param name="method">How it was measured, in a few words.</param>
    public static void Publish(string figure, string measured, string budget, string method)
    {
        var path = Path;
        lock (Gate)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            if (!File.Exists(path))
            {
                var header = "# Orders — measured performance\n\n"
                    + "Published by the module's integration suite. A figure outside its budget does\n"
                    + "not fail the build: spec §6 makes these budgets a person reviews, not gates.\n\n"
                    + "| Figure | Measured | Budget (spec §6) | How |\n"
                    + "|---|---|---|---|\n";

                File.WriteAllText(path, header);
            }

            File.AppendAllText(path, $"| {figure} | {measured} | {budget} | {method} |\n");
        }
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(System.IO.Path.Combine(dir.FullName, "ModularMonolith.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
