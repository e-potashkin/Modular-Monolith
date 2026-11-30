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

        return [.. moduleProjectsOnDisk
            .Select(FileNameOf)
            .Where(name => !declared.Contains(name))
            .Select(name => $"{WiringRule}: module project '{Path.GetFileNameWithoutExtension(name)}' is not a ProjectReference of the host.")];
    }

    /// <summary>A module's Domain assembly references neither MediatR nor Microsoft.EntityFrameworkCore.</summary>
    public static IReadOnlyList<string> CheckDomainPurity(string moduleName, Assembly domainAssembly)
    {
        var result = Types.InAssembly(domainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(ForbiddenInDomain)
            .GetResult();

        return [.. (result.FailingTypeNames ?? [])
            .Select(type => $"{DomainPurityRule}: module '{moduleName}' domain type '{type}' depends on MediatR or Microsoft.EntityFrameworkCore.")];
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
    /// A module's Application project does not reference the shared kernel's Infrastructure. The
    /// application layer depends on abstractions, not on the persistence that implements them —
    /// EF Core itself reaches it by decision (ADR-0006), which is a package, not this project.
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
                path => (IReadOnlyCollection<string>)[.. XDocument.Load(path)
                    .Descendants("ProjectReference")
                    .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
                    .Where(include => include.Length > 0)
                    .Select(include => Path.GetFileNameWithoutExtension(FileNameOf(include)))],
                StringComparer.Ordinal);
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
