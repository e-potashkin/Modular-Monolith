using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// The module boundary rules as pure checkers. Each takes its input explicitly and returns the
/// violations, each message naming both the module and the rule. Test infrastructure, not production code.
/// </summary>
public static class ModuleBoundaryRules
{
    public const string WiringRule = "R1 wiring completeness";
    public const string DomainPurityRule = "R2 domain purity";
    public const string IsolationRule = "R3 module isolation";
    public const string ApplicationLayeringRule = "R4 application layering";
    public const string FolderLayoutRule = "R5 folder layout";
    public const string SampleMarkerRule = "R6 no sample markers outside the template";

    /// <summary>R7 was removed with the type it named, so its number is not used again.</summary>
    public const string ContractCycleRule = "R8 no cycle among module contracts";

    /// <summary>
    /// The line the generator heads each sample file with, so a module author knows what to
    /// delete. It belongs in <c>.template/module/content/</c> and nowhere else.
    /// </summary>
    public const string SampleMarker = "SAMPLE: delete this file";

    private const string ModulesSegment = ".Modules.";
    private const string SharedKernelInfrastructure = "ModularMonolith.SharedKernel.Infrastructure";

    private static readonly string[] InternalLayers = ["Domain", "Application", "Infrastructure", "Api"];
    private static readonly string[] ForbiddenInDomain = ["MediatR", "Microsoft.EntityFrameworkCore"];

    /// <summary>Every module project on disk must be a ProjectReference of the host.</summary>
    public static IReadOnlyList<string> CheckWiring(
        IReadOnlyCollection<string> moduleProjectsOnDisk,
        IReadOnlyCollection<string> hostProjectReferences)
    {
        var declared = hostProjectReferences.Select(FileNameOf).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return [
            .. moduleProjectsOnDisk
                .Select(FileNameOf)
                .Where(name => !declared.Contains(name))
                .Select(name => $"{WiringRule}: module project '{Path.GetFileNameWithoutExtension(name)}' is not a ProjectReference of the host.")
        ];
    }

    /// <summary>A module's Domain assembly references neither MediatR nor Microsoft.EntityFrameworkCore.</summary>
    public static IReadOnlyList<string> CheckDomainPurity(string moduleName, Assembly domainAssembly)
    {
        var result = Types.InAssembly(domainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(ForbiddenInDomain)
            .GetResult();

        return [
            .. (result.FailingTypeNames ?? [])
                .Select(type => $"{DomainPurityRule}: module '{moduleName}' domain type '{type}' depends on MediatR or Microsoft.EntityFrameworkCore.")
        ];
    }

    /// <summary>
    /// Key: module assembly name (e.g. "ModularMonolith.Modules.Orders.Application"). Value: names of the
    /// assemblies it references. Another module's *.Contracts is allowed; its Domain, Application,
    /// Infrastructure or Api is a violation.
    /// </summary>
    public static IReadOnlyList<string> CheckIsolation(
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> dependenciesByAssembly)
    {
        var violations = new List<string>();
        foreach (var (assembly, dependencies) in dependenciesByAssembly)
        {
            var module = ModuleOf(assembly);
            if (module is null)
            {
                continue;
            }

            violations.AddRange(dependencies
                .Where(dependency => ModuleOf(dependency) is { } other
                    && !string.Equals(other, module, StringComparison.Ordinal)
                    && InternalLayers.Contains(LayerOf(dependency)))
                .Select(dependency => $"{IsolationRule}: module '{module}' ({assembly}) references '{dependency}', another module's internals."));
        }

        return violations;
    }

    /// <summary>
    /// The references modules declare to each other's <c>Contracts</c> form no cycle of any length.
    /// Two modules that must talk both ways use a module event for one direction.
    /// </summary>
    /// <param name="dependenciesByProject">Project name to the names of the projects it references.</param>
    /// <returns>One message per cycle found, naming the modules on it.</returns>
    public static IReadOnlyList<string> CheckContractCycles(
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> dependenciesByProject)
    {
        var arrows = ContractArrows(dependenciesByProject)
            .ToLookup(arrow => arrow.Downstream, arrow => arrow.Upstream, StringComparer.Ordinal);

        // A cycle is reported once, from its first module in ordinal order: the search from a module
        // never visits an earlier one.
        return [
            .. arrows
                .Select(group => group.Key)
                .Order(StringComparer.Ordinal)
                .Select(start => PathBackTo(start, start, arrows, []))
                .OfType<string>()
                .Select(path => $"{ContractCycleRule}: {path}. Use a module event for one direction.")
        ];
    }

    /// <summary>Which module uses the <c>Contracts</c> of which other module, each pair once.</summary>
    /// <param name="dependenciesByProject">Project name to the names of the projects it references.</param>
    /// <returns>The pairs. The upstream module owns the contracts, and the downstream module uses them.</returns>
    public static IReadOnlyList<(string Downstream, string Upstream)> ContractArrows(
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> dependenciesByProject)
    {
        ArgumentNullException.ThrowIfNull(dependenciesByProject);

        return [
            .. dependenciesByProject
                .SelectMany(project => project.Value, (project, dependency) => (Project: project.Key, Dependency: dependency))
                .Where(arrow => ModuleOf(arrow.Project) is { } from
                    && ModuleOf(arrow.Dependency) is { } to
                    && from != to
                    && LayerOf(arrow.Dependency) == "Contracts")
                .Select(arrow => (ModuleOf(arrow.Project)!, ModuleOf(arrow.Dependency)!))
                .Distinct()
        ];
    }

    private static string? PathBackTo(string start, string module, ILookup<string, string> arrows, HashSet<string> visited)
    {
        foreach (var next in arrows[module].Order(StringComparer.Ordinal))
        {
            if (next == start)
            {
                return $"{module} -> {start}";
            }

            if (string.CompareOrdinal(next, start) > 0
                && visited.Add(next)
                && PathBackTo(start, next, arrows, visited) is { } rest)
            {
                return $"{module} -> {rest}";
            }
        }

        return null;
    }

    /// <summary>
    /// A module's Application project does not reference the shared kernel's Infrastructure. The
    /// application layer depends on abstractions, not on the persistence that implements them —
    /// EF Core itself reaches it by decision, which is a package, not this project.
    /// </summary>
    /// <param name="dependenciesByProject">Project name to the names of the projects it references.</param>
    /// <returns>One message per violation.</returns>
    public static IReadOnlyList<string> CheckApplicationLayering(
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> dependenciesByProject)
    {
        ArgumentNullException.ThrowIfNull(dependenciesByProject);

        var violations = new List<string>();
        foreach (var (project, dependencies) in dependenciesByProject)
        {
            if (ModuleOf(project) is not { } module || !string.Equals(LayerOf(project), "Application", StringComparison.Ordinal))
            {
                continue;
            }

            violations.AddRange(dependencies
                .Where(dependency => string.Equals(dependency, SharedKernelInfrastructure, StringComparison.Ordinal))
                .Select(_ => $"{ApplicationLayeringRule}: module '{module}' ({project}) references '{SharedKernelInfrastructure}'; the application layer depends on abstractions, not on persistence."));
        }

        return violations;
    }

    /// <summary>
    /// What every module project under the given directory *declares* it references, read from the
    /// csproj files. A module's own test projects are not module projects and are left out, as they
    /// are for the wiring rule.
    /// </summary>
    /// <param name="modulesDirectory">The <c>src/Modules</c> directory.</param>
    /// <returns>Project name to the names of the projects it references.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> ProjectDependencies(string modulesDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modulesDirectory);

        if (!Directory.Exists(modulesDirectory))
        {
            return new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal);
        }

        var testsSegment = $"{Path.DirectorySeparatorChar}tests{Path.DirectorySeparatorChar}";
        var binSegment = $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}";
        var objSegment = $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}";

        var projects = Directory.GetFiles(modulesDirectory, "*.csproj", SearchOption.AllDirectories)
            .Where(path => !path.Contains(testsSegment, StringComparison.Ordinal)
                && !path.Contains(binSegment, StringComparison.Ordinal)
                && !path.Contains(objSegment, StringComparison.Ordinal))
            .ToList();

        // Two project files of one name would otherwise throw a bare "an item with the same key has
        // already been added", and the suite would report a crash where it should report the paths.
        var duplicate = projects
            .GroupBy(Path.GetFileNameWithoutExtension, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicate is not null)
        {
            throw new InvalidOperationException(
                $"Two module projects are named '{duplicate.Key}': "
                + string.Join(" and ", duplicate.Order(StringComparer.Ordinal))
                + ". A module project's name must be unique under src/Modules.");
        }

        return projects
            .ToDictionary(
                path => Path.GetFileNameWithoutExtension(path),
                path => (IReadOnlyCollection<string>)[
                    .. XDocument.Load(path)
                        .Descendants("ProjectReference")
                        .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
                        .Where(include => include.Length > 0)
                        .Select(include => Path.GetFileNameWithoutExtension(FileNameOf(include)))
                ],
                StringComparer.Ordinal);
    }

    /// <summary>
    /// Every module groups its layers the same way, and the folder path is the namespace. A reader
    /// who learns one module finds the next without looking; see <c>.claude/rules/csharp.md</c>.
    /// </summary>
    /// <param name="moduleRoot">A module's folder under <c>src/Modules</c>.</param>
    /// <returns>One message per violation.</returns>
    public static IReadOnlyList<string> CheckFolderLayout(string moduleRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleRoot);

        var module = new DirectoryInfo(moduleRoot).Name;
        var violations = new List<string>();

        foreach (var file in SourceFilesOf(moduleRoot))
        {
            var project = ProjectFolderOf(file, moduleRoot);
            if (project is null || !project.Contains($".Modules.{module}.", StringComparison.Ordinal))
            {
                continue;
            }

            var declared = DeclaredNamespaceOf(file);
            if (declared is null)
            {
                continue;
            }

            var expected = ExpectedNamespaceOf(file, moduleRoot, project);
            if (!string.Equals(declared, expected, StringComparison.Ordinal))
            {
                violations.Add(
                    $"{FolderLayoutRule}: '{Path.GetFileName(file)}' in module '{module}' declares namespace "
                    + $"'{declared}' but its folder path says '{expected}'.");
            }
        }

        return violations;
    }

    /// <summary>
    /// No file under the given roots carries the sample marker. The generator emits a sample its
    /// author deletes, so the marker is correct in <c>.template/module/content/</c> and nowhere
    /// else: a module that still carries it is one that was added to rather than replaced.
    /// </summary>
    /// <param name="roots">The folders to sweep — normally <c>src</c> and <c>shared</c>.</param>
    /// <returns>One message per file still carrying the marker.</returns>
    public static IReadOnlyList<string> CheckSampleMarkers(params string[] roots)
    {
        ArgumentNullException.ThrowIfNull(roots);

        return [
            .. roots
                .Where(Directory.Exists)
                .SelectMany(root => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                .Where(IsReadableSource)
                .Where(file => File.ReadAllText(file).Contains(SampleMarker, StringComparison.Ordinal))
                .Order(StringComparer.Ordinal)
                .Select(file => $"{SampleMarkerRule}: '{file}' still carries the sample marker — replace the sample.")
        ];
    }

    private static bool IsReadableSource(string path) =>
        !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
        && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
        && Path.GetExtension(path) is ".cs" or ".csproj" or ".json" or ".md" or ".sql" or ".slnf" or ".props";

    private static IEnumerable<string> SourceFilesOf(string moduleRoot) =>
        Directory.EnumerateFiles(moduleRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}tests{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static string? ProjectFolderOf(string file, string moduleRoot)
    {
        var rel = Path.GetRelativePath(moduleRoot, file).Split(Path.DirectorySeparatorChar);
        return rel.Length > 1 ? rel[0] : null;
    }

    private static string? DeclaredNamespaceOf(string file)
    {
        foreach (var line in File.ReadLines(file))
        {
            if (line.StartsWith("namespace ", StringComparison.Ordinal))
            {
                return line["namespace ".Length..].TrimEnd(';').Trim();
            }
        }

        return null;
    }

    private static string ExpectedNamespaceOf(string file, string moduleRoot, string project)
    {
        var parts = Path.GetRelativePath(moduleRoot, file).Split(Path.DirectorySeparatorChar);
        var folders = parts[1..^1];
        return folders.Length == 0 ? project : project + "." + string.Join('.', folders);
    }

    private static string FileNameOf(string path) => path.Replace('\\', '/').Split('/')[^1];

    private static string? ModuleOf(string assemblyName)
    {
        var index = assemblyName.IndexOf(ModulesSegment, StringComparison.Ordinal);
        return index < 0 ? null : assemblyName[(index + ModulesSegment.Length)..].Split('.')[0];
    }

    private static string? LayerOf(string assemblyName)
    {
        var parts = assemblyName[(assemblyName.IndexOf(ModulesSegment, StringComparison.Ordinal) + ModulesSegment.Length)..].Split('.');
        return parts.Length > 1 ? parts[1] : null;
    }
}
