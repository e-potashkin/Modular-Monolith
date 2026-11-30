using System.Reflection;
using System.Xml.Linq;
using ErrorOr;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// The repository-wide module boundary suite (ADR-0004). Each rule is proven against a deliberately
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

    // ---- R7 follow-up reporting ----
    [Test]
    public async Task FollowUpReporting_flags_a_handler_that_saves_and_never_reads_the_result()
    {
        var handlers = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["PlaceEntityNameCommandHandler"] = ["IRepository`1", "IUnitOfWork"],
        };

        var violations = ModuleBoundaryRules.CheckFollowUpReporting("Billing", handlers);

        await Assert.That(violations).Count().IsEqualTo(1);
        await Assert.That(violations[0]).Contains("PlaceEntityNameCommandHandler");
        await Assert.That(violations[0]).Contains("Billing");
        await Assert.That(violations[0]).Contains(ModuleBoundaryRules.FollowUpReportingRule);
    }

    [Test]
    public async Task FollowUpReporting_accepts_a_handler_that_reads_the_result()
    {
        var handlers = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["PlaceOrderCommandHandler"] = ["IRepository`1", "IUnitOfWork", "IDomainEventDispatchResult"],
        };

        await Assert.That(ModuleBoundaryRules.CheckFollowUpReporting("Orders", handlers)).IsEmpty();
    }

    [Test]
    public async Task FollowUpReporting_ignores_a_handler_that_saves_nothing()
    {
        var handlers = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["GetOrderQueryHandler"] = ["IRepository`1"],
        };

        await Assert.That(ModuleBoundaryRules.CheckFollowUpReporting("Orders", handlers)).IsEmpty();
    }

    [Test]
    public async Task FollowUpReporting_flags_a_handler_that_saves_through_a_scope_it_creates()
    {
        // Taking IUnitOfWork is not the only way to save: PlaceOrderCommandHandler resolves one
        // from a scope it creates. A handler that does only that must not escape the rule.
        var handlers = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["PlaceThingCommandHandler"] = ["IRepository`1", "IServiceScopeFactory"],
        };

        var violations = ModuleBoundaryRules.CheckFollowUpReporting("Billing", handlers);

        await Assert.That(violations).Count().IsEqualTo(1);
        await Assert.That(violations[0]).Contains("PlaceThingCommandHandler");
    }

    [Test]
    public async Task FollowUpReporting_flags_a_handler_that_saves_through_a_context_directly()
    {
        var handlers = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["PlaceThingCommandHandler"] = ["BillingDbContext"],
        };

        await Assert.That(ModuleBoundaryRules.CheckFollowUpReporting("Billing", handlers)).Count().IsEqualTo(1);
    }

    [Test]
    public async Task CommandHandlerDependencies_finds_a_handler_by_its_interface_not_its_name()
    {
        // The repository enforces no naming convention for a handler type, so a rule keyed on a
        // name suffix is one rename away from passing vacuously. This fixture is named nothing
        // like "CommandHandler" and must still be found. It lives in this assembly, so the
        // fixture needs no module present — the CI job that blanks the modules still runs it.
        var found = ModuleBoundaryRules.CommandHandlerDependencies(typeof(ModuleBoundaryTests).Assembly);

        var key = found.Keys.SingleOrDefault(name => name.EndsWith(nameof(PlaceSomething), StringComparison.Ordinal));

        await Assert.That(key).IsNotNull();

        // Keyed by full name, so two handlers sharing a simple name are both reported rather
        // than making the dictionary throw.
        await Assert.That(key!.Contains('.', StringComparison.Ordinal)).IsTrue();
        await Assert.That(found[key]).Contains("IUnitOfWork");
    }

    [Test]
    public async Task FollowUpReporting_holds_for_every_module_present()
    {
        var inspected = ModuleApplicationAssemblies()
            .Select(pair => (pair.Module, Handlers: ModuleBoundaryRules.CommandHandlerDependencies(pair.Assembly)))
            .ToArray();

        // The floor: with no module present, or with discovery broken, the sweep below would pass
        // by inspecting nothing. The other rules scan the filesystem; this one scans assemblies.
        await Assert.That(inspected.Sum(pair => pair.Handlers.Count)).IsGreaterThan(0)
            .Because("R7 inspected no command handler at all, so it cannot have enforced anything.");

        var violations = inspected
            .SelectMany(pair => ModuleBoundaryRules.CheckFollowUpReporting(pair.Module, pair.Handlers))
            .ToArray();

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
        // would never appear. ADR-0002 names that blind spot.
        var dependencies = ModuleBoundaryRules.ProjectDependencies(
            Path.Combine(RepositoryRoot(), "src", "Modules"));

        var violations = ModuleBoundaryRules.CheckIsolation(dependencies);

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    // ---- helpers ----
    private static IReadOnlyList<Assembly> DiscoveredModuleAssemblies() => ModuleDiscovery.DiscoverAssemblies();

    /// <summary>Every present module's Application assembly, paired with the module's name.</summary>
    private static IReadOnlyList<(string Module, Assembly Assembly)> ModuleApplicationAssemblies() =>
        [.. DiscoveredModuleAssemblies()
            .SelectMany(assembly => assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name ?? string.Empty)
                .Append(assembly.GetName().Name ?? string.Empty))
            .Where(name => name.Contains(".Modules.", StringComparison.Ordinal)
                && name.EndsWith(".Application", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Select(name => (ModuleNameOf(name), System.Reflection.Assembly.Load(name)))];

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

/// <summary>The command the discovery fixture handles.</summary>
/// <param name="Reference">Any value; the fixture never reads it.</param>
internal sealed record PlaceSomethingCommand(string Reference) : ICommand<Guid>;

/// <summary>
/// A command handler named nothing like one, and taking a unit of work and the dispatch result,
/// so R7's discovery half has a fixture that does not depend on any module being present.
/// </summary>
/// <param name="unitOfWork">Never used; the fixture exists for its constructor signature.</param>
/// <param name="dispatchResult">Never used; see above.</param>
internal sealed class PlaceSomething(IUnitOfWork unitOfWork, IDomainEventDispatchResult dispatchResult)
    : ICommandHandler<PlaceSomethingCommand, Guid>
{
    public Task<ErrorOr<Guid>> Handle(PlaceSomethingCommand request, CancellationToken cancellationToken) =>
        Task.FromResult<ErrorOr<Guid>>(unitOfWork is null || dispatchResult is null ? Guid.Empty : Guid.Empty);
}
