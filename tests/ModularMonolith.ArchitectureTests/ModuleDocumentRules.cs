using System.Text.RegularExpressions;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// What the documents say about the modules is true: a README names only code that exists, and the
/// context map shows the dependencies the modules declare.
/// </summary>
public static partial class ModuleDocumentRules
{
    /// <summary>The first row of the context map in the repository's README.</summary>
    public const string ContextMapHeader = "| Downstream | Upstream | How |";

    // A README writes a layer's name as code too, and that is a project, not a type.
    private static readonly string[] Layers = ["Domain", "Application", "Infrastructure", "Api", "Contracts"];

    /// <summary>
    /// Every type a text writes as code exists, and so does every member written as
    /// <c>Type.Member</c>. Fenced blocks are left out: they hold commands and drawings.
    /// </summary>
    /// <param name="document">The Markdown text.</param>
    /// <param name="types">The types it may name.</param>
    /// <returns>One message per name that does not exist.</returns>
    public static IReadOnlyList<string> CheckNames(string document, IReadOnlyCollection<Type> types)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(types);

        return [
            .. NamesIn(document)
                .Except(Layers, StringComparer.Ordinal)
                .Where(name => !ModuleShapeRules.Exists(name, types))
                .Select(name => $"The document names '{name}', which does not exist.")
        ];
    }

    /// <summary>The types and members a text writes as code, outside its fenced blocks.</summary>
    /// <param name="document">The Markdown text.</param>
    /// <returns>Each name once.</returns>
    public static IReadOnlyList<string> NamesIn(string document) =>
        [.. CodeName().Matches(FencedBlock().Replace(document, string.Empty)).Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal)];

    /// <summary>The context map has one row for each module that uses the contracts of another, and no other row.</summary>
    /// <param name="document">The Markdown text that holds the map.</param>
    /// <param name="dependenciesByProject">Project name to the names of the projects it references.</param>
    /// <returns>One message per missing row and per row that no dependency backs.</returns>
    public static IReadOnlyList<string> CheckContextMap(
        string document,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> dependenciesByProject)
    {
        ArgumentNullException.ThrowIfNull(document);

        var drawn = ContextMapRows(document)
            .Select(row => row.Split('|', StringSplitOptions.TrimEntries))
            .Select(cells => (Downstream: cells[1], Upstream: cells[2]))
            .ToArray();
        var declared = ModuleBoundaryRules.ContractArrows(dependenciesByProject);

        return [
            .. declared.Except(drawn).Select(arrow => $"The context map has no row for {arrow.Downstream}, which uses {arrow.Upstream}."),
            .. drawn.Except(declared).Select(arrow => $"The context map says that {arrow.Downstream} uses {arrow.Upstream}, and it does not."),
        ];
    }

    /// <summary>The rows of the context map, without its header.</summary>
    /// <param name="document">The Markdown text that holds the map.</param>
    /// <returns>The rows, or none when there is no map.</returns>
    public static IReadOnlyList<string> ContextMapRows(string document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return [
            .. document
                .Split('\n')
                .SkipWhile(line => !line.StartsWith(ContextMapHeader, StringComparison.Ordinal))
                .Skip(2)
                .TakeWhile(line => line.StartsWith('|'))
        ];
    }

    [GeneratedRegex("^```.*?^```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex FencedBlock();

    // A word that starts with a capital and holds a small letter: Order, IUnitOfWork, Order.Place.
    [GeneratedRegex(@"`([A-Z][A-Za-z0-9]*[a-z][A-Za-z0-9]*(?:\.[A-Z][A-Za-z0-9]*)?)`")]
    private static partial Regex CodeName();
}
