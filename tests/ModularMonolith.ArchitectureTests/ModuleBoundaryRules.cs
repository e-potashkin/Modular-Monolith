using System.Reflection;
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

    private const string ModulesSegment = ".Modules.";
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
