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
    /// <c>Type.Member</c>. The same holds for a Mermaid drawing, and each state it draws is a value of
    /// an enum. Every other fenced block is left out: it holds commands or a folder tree.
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
                .Select(name => $"The document names '{name}', which does not exist."),
            .. StatesIn(document)
                .Where(state => !types.Any(type => type.IsEnum && Enum.IsDefined(type, state)))
                .Select(state => $"The document draws the state '{state}', which no enum holds."),
        ];
    }

    /// <summary>The types and members a text writes as code, and those its Mermaid drawings show.</summary>
    /// <param name="document">The Markdown text.</param>
    /// <returns>Each name once.</returns>
    public static IReadOnlyList<string> NamesIn(string document) =>
    [
        .. CodeName().Matches(FencedBlock().Replace(document, string.Empty)).Select(match => match.Groups[1].Value)
            .Concat(Drawings(document).SelectMany(drawing => DrawnName().Matches(drawing)).Select(match => match.Value))
            .Distinct(StringComparer.Ordinal)
    ];

    /// <summary>The Mermaid blocks of a text, with their fences.</summary>
    /// <param name="document">The Markdown text.</param>
    /// <returns>The blocks, in order.</returns>
    public static IReadOnlyList<string> Drawings(string document) =>
        [.. FencedBlock().Matches(document).Select(match => match.Value).Where(block => block.StartsWith("```mermaid", StringComparison.Ordinal))];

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

    private static IEnumerable<string> StatesIn(string document) =>
        Drawings(document)
            .Where(drawing => drawing.Contains("stateDiagram", StringComparison.Ordinal))
            .SelectMany(drawing => Transition().Matches(drawing))
            .SelectMany(match => new[] { match.Groups[1].Value, match.Groups[2].Value })
            .Where(state => state != "[*]")
            .Distinct(StringComparer.Ordinal);

    [GeneratedRegex("^```.*?^```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex FencedBlock();

    // A word that starts with a capital and holds a small letter: Order, IUnitOfWork, Order.Place.
    [GeneratedRegex(@"`([A-Z][A-Za-z0-9]*[a-z][A-Za-z0-9]*(?:\.[A-Z][A-Za-z0-9]*)?)`")]
    private static partial Regex CodeName();

    // A drawing has no code marks, so only a shape that no plain word has counts as a name:
    // Order.Place, OrderLine, IModule. A single word, such as Order, is read as plain text.
    [GeneratedRegex(@"\b(?:[A-Z][A-Za-z0-9]*[a-z][A-Za-z0-9]*\.[A-Z][A-Za-z0-9]*|[A-Z][A-Za-z0-9]*[a-z][A-Z][A-Za-z0-9]*|I[A-Z][a-z][A-Za-z0-9]*)\b")]
    private static partial Regex DrawnName();

    // One arrow of a state diagram, with the state on each side.
    [GeneratedRegex(@"^\s*(\[\*\]|\w+)\s*-->\s*(\[\*\]|\w+)", RegexOptions.Multiline)]
    private static partial Regex Transition();
}
