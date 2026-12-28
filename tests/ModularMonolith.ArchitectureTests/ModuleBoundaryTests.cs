using System.Reflection;
using System.Xml.Linq;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// The repository-wide module boundary suite. Each rule is proven against a deliberately
/// broken fixture — those fixture tests are what make the rules bite, because the tests that scan
/// the repository pass vacuously when src/Modules holds nothing to inspect.
/// </summary>
public sealed class ModuleBoundaryTests
{
    private const string OrdersApp = "ModularMonolith.Modules.Orders.Application";

    // ---- R1 wiring completeness ----
    [Test]
    public async Task Wiring_flags_a_module_project_the_host_does_not_declare()
    {
        string[] onDisk = ["Orders/ModularMonolith.Modules.Orders.Api/ModularMonolith.Modules.Orders.Api.csproj"];
        string[] declared = [];

        var violations = ModuleBoundaryRules.CheckWiring(onDisk, declared);

        await Assert.That(violations).Count().IsEqualTo(1);
        await Assert.That(violations[0]).Contains("ModularMonolith.Modules.Orders.Api");
        await Assert.That(violations[0]).Contains(ModuleBoundaryRules.WiringRule);
    }

    [Test]
    public async Task Wiring_accepts_a_module_project_the_host_declares()
    {
        string[] onDisk = ["Orders/ModularMonolith.Modules.Orders.Api/ModularMonolith.Modules.Orders.Api.csproj"];
        string[] declared = ["..\\..\\Modules\\Orders\\ModularMonolith.Modules.Orders.Api\\ModularMonolith.Modules.Orders.Api.csproj"];

        await Assert.That(ModuleBoundaryRules.CheckWiring(onDisk, declared)).IsEmpty();
    }

    [Test]
    public async Task Wiring_holds_for_the_repository()
    {
        var root = RepositoryRoot();
        var modulesDir = Path.Combine(root, "src", "Modules");
        var onDisk = Directory.Exists(modulesDir)
            ? Directory.GetFiles(modulesDir, "*.csproj", SearchOption.AllDirectories)
                .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}tests{Path.DirectorySeparatorChar}"))
                .Select(path => Path.GetRelativePath(modulesDir, path))
                .ToArray()
            : [];
        var hostCsproj = Path.Combine(root, "src", "Host", "ModularMonolith.Host", "ModularMonolith.Host.csproj");
        var declared = XDocument.Load(hostCsproj)
            .Descendants("ProjectReference")
            .Select(e => (string?)e.Attribute("Include") ?? string.Empty)
            .ToArray();

        var violations = ModuleBoundaryRules.CheckWiring(onDisk, declared);

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    // ---- R2 domain purity ----
    [Test]
    public async Task DomainPurity_flags_a_domain_that_references_the_orm()
    {
        // Stand-in: the SharedKernel.Infrastructure assembly genuinely references EF Core, so it plays
        // the "broken domain" of a module named Orders. No real module exists yet to break on purpose.
        var brokenDomain = typeof(ModularMonolith.SharedKernel.Infrastructure.Persistence.ModuleDataAccess).Assembly;

        var violations = ModuleBoundaryRules.CheckDomainPurity("Orders", brokenDomain);

        await Assert.That(violations).IsNotEmpty();
        await Assert.That(violations.All(v => v.Contains("Orders") && v.Contains(ModuleBoundaryRules.DomainPurityRule))).IsTrue();
    }

    [Test]
    public async Task DomainPurity_accepts_a_domain_with_no_mediator_or_orm()
    {
        // SharedKernel.Domain references neither library (LayeringTests enforces the same).
        var cleanDomain = typeof(Entity).Assembly;

        await Assert.That(ModuleBoundaryRules.CheckDomainPurity("Orders", cleanDomain)).IsEmpty();
    }

    [Test]
    public async Task DomainPurity_holds_for_every_discovered_module()
    {
        var violations = DiscoveredModuleAssemblies()
            .Where(a => a.GetName().Name!.EndsWith(".Domain", StringComparison.Ordinal))
            .SelectMany(a => ModuleBoundaryRules.CheckDomainPurity(ModuleNameOf(a.GetName().Name!), a))
            .ToArray();

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    // ---- R3 module isolation ----
    [Test]
    public async Task Isolation_flags_a_reference_to_another_modules_internals()
    {
        var dependencies = new Dictionary<string, IReadOnlyCollection<string>>
        {
            [OrdersApp] = ["ModularMonolith.Modules.Billing.Domain"],
        };

        var violations = ModuleBoundaryRules.CheckIsolation(dependencies);

        await Assert.That(violations).Count().IsEqualTo(1);
        await Assert.That(violations[0]).Contains("Orders");
        await Assert.That(violations[0]).Contains("Billing.Domain");
        await Assert.That(violations[0]).Contains(ModuleBoundaryRules.IsolationRule);
    }

    [Test]
    [Arguments("Domain")]
    [Arguments("Application")]
    [Arguments("Infrastructure")]
    [Arguments("Api")]
    public async Task Isolation_flags_every_internal_layer_of_another_module(string layer)
    {
        var dependencies = new Dictionary<string, IReadOnlyCollection<string>>
        {
            [OrdersApp] = [$"ModularMonolith.Modules.Billing.{layer}"],
        };

        await Assert.That(ModuleBoundaryRules.CheckIsolation(dependencies)).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Isolation_allows_another_modules_contracts_and_its_own_layers()
    {
        var dependencies = new Dictionary<string, IReadOnlyCollection<string>>
        {
            [OrdersApp] =
            [
                "ModularMonolith.Modules.Billing.Contracts",
                "ModularMonolith.Modules.Orders.Domain",
                "ModularMonolith.SharedKernel.Application",
            ],
        };

        await Assert.That(ModuleBoundaryRules.CheckIsolation(dependencies)).IsEmpty();
    }

    [Test]
    public async Task Application_layering_flags_a_module_application_that_reaches_the_shared_infrastructure()
    {
        var dependencies = new Dictionary<string, IReadOnlyCollection<string>>
        {
            [OrdersApp] = ["ModularMonolith.SharedKernel.Infrastructure"],
        };

        var violations = ModuleBoundaryRules.CheckApplicationLayering(dependencies);

        await Assert.That(violations).Count().IsEqualTo(1);
        await Assert.That(violations[0]).Contains("Orders");
        await Assert.That(violations[0]).Contains("SharedKernel.Infrastructure");
        await Assert.That(violations[0]).Contains(ModuleBoundaryRules.ApplicationLayeringRule);
    }

    [Test]
    public async Task Application_layering_allows_the_shared_application_and_leaves_other_layers_alone()
    {
        var dependencies = new Dictionary<string, IReadOnlyCollection<string>>
        {
            [OrdersApp] = ["ModularMonolith.SharedKernel.Application", "ModularMonolith.Modules.Orders.Domain"],

            // Infrastructure is where persistence belongs; the rule is about the application layer.
            ["ModularMonolith.Modules.Orders.Infrastructure"] = ["ModularMonolith.SharedKernel.Infrastructure"],
        };

        await Assert.That(ModuleBoundaryRules.CheckApplicationLayering(dependencies)).IsEmpty();
    }

    [Test]
    public async Task Folder_layout_flags_a_namespace_that_does_not_follow_its_folder()
    {
        var scratch = Directory.CreateTempSubdirectory("mm-layout-");
        try
        {
            var moduleRoot = Path.Combine(scratch.FullName, "Sample");
            var project = Path.Combine(moduleRoot, "ModularMonolith.Modules.Sample.Domain", "Entities");
            Directory.CreateDirectory(project);
            File.WriteAllText(
                Path.Combine(project, "Thing.cs"),
                "namespace ModularMonolith.Modules.Sample.Domain;\n\npublic sealed class Thing;\n");

            var violations = ModuleBoundaryRules.CheckFolderLayout(moduleRoot);

            await Assert.That(violations).Count().IsEqualTo(1);
            await Assert.That(violations[0]).Contains("Thing.cs");
            await Assert.That(violations[0]).Contains(ModuleBoundaryRules.FolderLayoutRule);
        }
        finally
        {
            scratch.Delete(recursive: true);
        }
    }

    [Test]
    public async Task Folder_layout_holds_for_every_module_on_disk()
    {
        var modules = Path.Combine(RepositoryRoot(), "src", "Modules");
        var violations = Directory.GetDirectories(modules)
            .SelectMany(ModuleBoundaryRules.CheckFolderLayout)
            .ToList();

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    [Test]
    public async Task Application_layering_holds_for_every_module_project_on_disk()
    {
        var dependencies = ModuleBoundaryRules.ProjectDependencies(
            Path.Combine(RepositoryRoot(), "src", "Modules"));

        var violations = ModuleBoundaryRules.CheckApplicationLayering(dependencies);

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    [Test]
    public async Task Isolation_holds_for_every_module_project_on_disk()
    {
        // Read from the csproj files, not from GetReferencedAssemblies: the compiler keeps only
        // the references a project actually uses, so a forbidden reference added but not yet used
        // would never appear. Discovery reads the manifest for the same reason.
        var dependencies = ModuleBoundaryRules.ProjectDependencies(
            Path.Combine(RepositoryRoot(), "src", "Modules"));

        var violations = ModuleBoundaryRules.CheckIsolation(dependencies);

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    [Test]
    [Arguments("Domain")]
    [Arguments("Application")]
    [Arguments("Infrastructure")]
    [Arguments("Api")]
    public async Task Isolation_flags_orders_reaching_past_the_catalogs_contracts(string layer)
    {
        var violations = ModuleBoundaryRules.CheckIsolation(References(("Orders", $"Catalog.{layer}")));

        await Assert.That(violations.Single()).Contains($"ModularMonolith.Modules.Catalog.{layer}");
    }

    // ---- R8 contract cycles ----
    [Test]
    public async Task Contract_cycles_flags_a_catalog_that_references_the_contracts_of_orders()
    {
        var violations = ModuleBoundaryRules.CheckContractCycles(
            References(("Orders", "Catalog.Contracts"), ("Catalog", "Orders.Contracts")));

        await Assert.That(violations).Count().IsEqualTo(1);
        await Assert.That(violations[0]).Contains(ModuleBoundaryRules.ContractCycleRule);
        await Assert.That(violations[0]).Contains("Catalog -> Orders -> Catalog");
    }

    [Test]
    public async Task Contract_cycles_flags_any_two_modules_that_reference_each_other()
    {
        // The references sit in different layers: the graph has one node per module, not per project.
        var dependencies = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["ModularMonolith.Modules.Billing.Api"] = ["ModularMonolith.Modules.Shipping.Contracts"],
            ["ModularMonolith.Modules.Shipping.Contracts"] = ["ModularMonolith.Modules.Billing.Contracts"],
        };

        var violations = ModuleBoundaryRules.CheckContractCycles(dependencies);

        await Assert.That(violations.Single()).Contains("Billing -> Shipping -> Billing");
    }

    [Test]
    public async Task Contract_cycles_flags_a_ring_of_three_modules_and_leaves_out_the_module_beside_it()
    {
        var violations = ModuleBoundaryRules.CheckContractCycles(References(
            ("Billing", "Shipping.Contracts"),
            ("Shipping", "Orders.Contracts"),
            ("Orders", "Billing.Contracts"),
            ("Audit", "Billing.Contracts")));

        await Assert.That(violations.Single()).Contains("Billing -> Shipping -> Orders -> Billing");
        await Assert.That(violations.Single()).DoesNotContain("Audit");
    }

    [Test]
    public async Task Contract_cycles_allows_one_way_references_and_a_modules_own_contracts()
    {
        var violations = ModuleBoundaryRules.CheckContractCycles(References(
            ("Orders", "Orders.Contracts"),
            ("Orders", "Catalog.Contracts"),
            ("Shipping", "Orders.Contracts"),
            ("Shipping", "Catalog.Contracts")));

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task Contract_cycles_holds_for_every_module_on_disk()
    {
        var dependencies = ModuleBoundaryRules.ProjectDependencies(
            Path.Combine(RepositoryRoot(), "src", "Modules"));

        // Orders asks the Catalog, so an empty graph would mean the reader stopped finding references.
        await Assert.That(dependencies[OrdersApp]).Contains("ModularMonolith.Modules.Catalog.Contracts");

        var violations = ModuleBoundaryRules.CheckContractCycles(dependencies);

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    // ---- helpers ----

    /// <summary>Declared references, each from a module's Application project to a project of another module.</summary>
    private static Dictionary<string, IReadOnlyCollection<string>> References(params (string From, string To)[] references) =>
        references
            .GroupBy(reference => reference.From, StringComparer.Ordinal)
            .ToDictionary(
                group => $"ModularMonolith.Modules.{group.Key}.Application",
                group => (IReadOnlyCollection<string>)[.. group.Select(reference => $"ModularMonolith.Modules.{reference.To}")],
                StringComparer.Ordinal);

    private static IReadOnlyList<Assembly> DiscoveredModuleAssemblies() => ModuleDiscovery.DiscoverAssemblies();

    private static string ModuleNameOf(string assemblyName)
    {
        var rest = assemblyName[(assemblyName.IndexOf(".Modules.", StringComparison.Ordinal) + ".Modules.".Length)..];
        return rest.Split('.')[0];
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ModularMonolith.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
