using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// A refusal is a value here, not an exception, so a caller that drops it hides it. The compiled code
/// does not show whether a result was dropped on purpose, so the rule reads the source.
/// </summary>
public static class IgnoredResultRules
{
    // A partial method whose body a source generator writes. No generator runs here.
    private const string MissingGeneratedBody = "CS8795";

    /// <summary>Every <c>ErrorOr</c> a statement receives is used, or dropped openly with <c>_ =</c>.</summary>
    /// <param name="sources">The path and the text of each source file of one project.</param>
    /// <param name="assemblyName">The project's assembly, which the sources stand for.</param>
    /// <returns>One message per result dropped in silence, and one per error that stops the reading.</returns>
    public static IReadOnlyList<string> Check(IEnumerable<(string Path, string Text)> sources, string assemblyName)
    {
        ArgumentNullException.ThrowIfNull(sources);

        var compilation = CSharpCompilation.Create(
            assemblyName,
            sources.Select(source => CSharpSyntaxTree.ParseText(source.Text, new CSharpParseOptions(LanguageVersion.Latest), source.Path)),
            References(assemblyName),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        // A type the compiler cannot resolve would hide a dropped result, so an error is a violation too.
        string[] errors = [
            .. compilation.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Id != MissingGeneratedBody)
                .Select(diagnostic => $"The source of {assemblyName} cannot be read: {diagnostic}")
        ];

        return errors.Length > 0
            ? errors
            : [.. compilation.SyntaxTrees.SelectMany(tree => DroppedIn(tree, compilation.GetSemanticModel(tree)))];
    }

    private static IEnumerable<string> DroppedIn(SyntaxTree tree, SemanticModel model) =>
        tree.GetRoot().DescendantNodes()
            .Where(node => node is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or EqualsValueClauseSyntax)
            .Select(node => model.GetOperation(node))
            .OfType<IOperation>()
            .SelectMany(operation => operation.DescendantsAndSelf())
            .OfType<IExpressionStatementOperation>()
            .Where(statement => statement.Operation is not IAssignmentOperation && IsErrorOr(statement.Operation.Type))
            .Select(statement => statement.Syntax)
            .Distinct()
            .Select(syntax =>
                $"{Path.GetFileName(tree.FilePath)}:{syntax.GetLocation().GetLineSpan().StartLinePosition.Line + 1} ignores the result of '{syntax}'. "
                + "Return its errors, or write '_ =' and say why no refusal can matter.");

    // A call through ?. gives a nullable result.
    private static bool IsErrorOr(ITypeSymbol? type) => type is INamedTypeSymbol named
        && (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            ? IsErrorOr(named.TypeArguments[0])
            : named is { Name: "ErrorOr", IsGenericType: true, ContainingNamespace.Name: "ErrorOr" });

    // What this test process runs with: the framework, the packages and every module.
    private static IEnumerable<MetadataReference> References(string except) =>
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => Path.GetFileNameWithoutExtension(path) != except)
            .Select(path => MetadataReference.CreateFromFile(path));
}
