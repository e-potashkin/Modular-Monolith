using System.Text.RegularExpressions;

namespace ModularMonolith.ArchitectureTests;

/// <summary>Searches for the names of machinery this repository removed and must not grow back.</summary>
public static partial class RetiredTerms
{
    private static readonly string[] SkippedFolders = ["tests", "bin", "obj"];

    private static readonly string[] ReadExtensions =
        [".cs", ".csproj", ".props", ".json", ".md", ".sql", ".sh", ".yml", ".yaml"];

    /// <summary>Reads every source file and document under the given paths, tests and build output excluded.</summary>
    /// <param name="paths">Folders to walk, or single files.</param>
    /// <returns>The files read, and one message per line that carries a retired term.</returns>
    public static (IReadOnlyList<string> Files, IReadOnlyList<string> Violations) Scan(params string[] paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        string[] files = [.. paths.SelectMany(FilesOf).Order(StringComparer.Ordinal)];
        string[] violations = [.. files.SelectMany(ViolationsOf)];
        return (files, violations);
    }

    private static IEnumerable<string> FilesOf(string path) =>
        File.Exists(path)
            ? [path]
            : Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                .Where(file => ReadExtensions.Contains(Path.GetExtension(file), StringComparer.Ordinal))
                .Where(file => !Path.GetRelativePath(path, file)
                    .Split(Path.DirectorySeparatorChar)
                    .Any(SkippedFolders.Contains));

    private static IEnumerable<string> ViolationsOf(string file) =>
        File.ReadLines(file)
            .Select((line, index) => (Match: Retired().Match(line), Number: index + 1))
            .Where(found => found.Match.Success)
            .Select(found => $"{file}:{found.Number} mentions the retired term '{found.Match.Value}'.");

    // Each name is matched whole or by its stem, so a word that only contains one does not count.
    [GeneratedRegex(
        """
        DomainEventDispatchResult
        | \bdispatch\ result
        | Follow-?Up
        | \bre-?rais(e|ing)
        | \bDbUpdateConcurrencyException\b
        | \bxmin\b
        | \bconcurrency\ token
        | \bIsConcurrencyToken\b
        | \bIsRowVersion\b
        | \bConcurrencyCheck\b
        | \bOrderChangedConcurrently\b
        | \bIIntegrationEvent\b
        | \bIsValidTransition\b
        | \bcaller[-\ ]?reference
        | \bPlaceOrderCommand\(string\b
        | \bretry-safe\b
        | \bcheck[-\ ]before[-\ ]execut
        """,
        RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant)]
    private static partial Regex Retired();
}
