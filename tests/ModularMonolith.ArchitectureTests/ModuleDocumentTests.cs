using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// A document that names code goes stale in silence when the code is renamed. These tests read each
/// module's README and the context map, and each check is also proven against a text that breaks it.
/// </summary>
public sealed class ModuleDocumentTests
{
    private static readonly Dictionary<string, IReadOnlyCollection<string>> OrdersUsesCatalog = new()
    {
        ["ModularMonolith.Modules.Orders.Domain"] = [],
        ["ModularMonolith.Modules.Orders.Application"] =
            ["ModularMonolith.Modules.Orders.Contracts", "ModularMonolith.Modules.Catalog.Contracts"],
    };

    private static readonly string[] SharedAssemblies =
    [
        "ModularMonolith.SharedKernel.Domain",
        "ModularMonolith.SharedKernel.Application",
        "ModularMonolith.SharedKernel.Infrastructure",
        "ModularMonolith.SharedKernel.Api",
        "ModularMonolith.Contracts",
    ];

    [Test]
    [Arguments("`MissingType`", "MissingType")]
    [Arguments("`Sample.Missing`", "Sample.Missing")]
    [Arguments("```\n`Fenced`\n```\nText with `Missing` after a block.", "Missing")]
    [Arguments("```mermaid\nflowchart LR\n    a(\"MissingType\") --> b\n```", "MissingType")]
    [Arguments("```mermaid\nsequenceDiagram\n    a->>b: IMissing\n```", "IMissing")]
    [Arguments("```mermaid\nstateDiagram-v2\n    [*] --> Open: Sample.Missing\n```", "Sample.Missing")]
    [Arguments("```mermaid\nstateDiagram-v2\n    Open --> Missing: Sample.Known\n```", "Missing")]
    [Arguments("```mermaid\nstateDiagram-v2\n    Missing --> [*]\n```", "Missing")]
    public async Task A_name_that_does_not_exist_is_flagged(string text, string name)
    {
        var violations = ModuleDocumentRules.CheckNames(text, [typeof(Sample), typeof(SampleStatus)]);

        await Assert.That(violations.Single()).Contains($"'{name}'");
    }

    [Test]
    [Arguments("`Sample` and `Sample.Known`")]
    [Arguments("The `Contracts` project, `tests/`, `POST /api/v1/orders`, `ErrorOr<Order>`, `notHeld`, `409` and Prose")]
    [Arguments("```\ndotnet test --project Missing `Missing`\n```")]
    [Arguments("```mermaid\nflowchart LR\n    a(\"HTTP caller\") -->|\"asks Catalog\"| b(\"SampleStatus\")\n    classDef a fill:#E8863A26\n```")]
    [Arguments("```mermaid\nstateDiagram-v2\n    direction LR\n    [*] --> Open: Sample.Known\n    Open --> Closed\n    Closed --> [*]\n```")]
    public async Task What_exists_and_what_names_no_type_is_accepted(string text) =>
        await Assert.That(ModuleDocumentRules.CheckNames(text, [typeof(Sample), typeof(SampleStatus)])).IsEmpty();

    [Test]
    [MethodDataSource(typeof(ModuleOwnershipTests), nameof(ModuleOwnershipTests.ModulesOnDisk))]
    public async Task The_readme_of_a_module_names_only_what_exists(string module)
    {
        var path = Path.Combine(RepositoryRoot(), "src", "Modules", module, "README.md");
        await Assert.That(File.Exists(path)).IsTrue().Because($"module '{module}' has no README.md");

        var readme = await File.ReadAllTextAsync(path);
        var violations = ModuleDocumentRules.CheckNames(readme, NameableTypes());

        await Assert.That(ModuleDocumentRules.NamesIn(readme)).IsNotEmpty();
        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    [Test]
    [Arguments("", "no row for Orders, which uses Catalog")]
    [Arguments("| Orders | Catalog | asks |\n| Catalog | Orders | asks |\n", "Catalog uses Orders, and it does not")]
    public async Task A_context_map_that_differs_from_the_dependencies_is_flagged(string rows, string message)
    {
        var map = $"{ModuleDocumentRules.ContextMapHeader}\n|---|---|---|\n{rows}\nMore text.";

        var violations = ModuleDocumentRules.CheckContextMap(map, OrdersUsesCatalog);

        await Assert.That(violations.Single()).Contains(message);
    }

    [Test]
    public async Task The_context_map_shows_each_dependency_between_modules_and_names_only_what_exists()
    {
        var readme = await File.ReadAllTextAsync(Path.Combine(RepositoryRoot(), "README.md"));
        var dependencies = ModuleBoundaryRules.ProjectDependencies(Path.Combine(RepositoryRoot(), "src", "Modules"));

        string[] violations = [
            .. ModuleDocumentRules.CheckContextMap(readme, dependencies),
            .. ModuleDocumentRules.CheckNames(
                string.Join('\n', [.. ModuleDocumentRules.ContextMapRows(readme), .. ModuleDocumentRules.Drawings(readme)]),
                NameableTypes()),
        ];

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    /// <summary>What a module's README may name: every module, the shared kernel and the wire contract.</summary>
    private static Type[] NameableTypes() =>
    [
        .. ModuleDiscovery.DiscoverAssemblies()
            .Concat(SharedAssemblies.Select(System.Reflection.Assembly.Load))
            .SelectMany(assembly => assembly.GetTypes())
    ];

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ModularMonolith.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private enum SampleStatus
    {
        Open,
        Closed,
    }

    private static class Sample
    {
        public const int Known = 1;
    }
}
