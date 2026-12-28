using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Domain.Abstractions;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// What a module owns: its domain model, its tables and its folder of the wire contract. Each rule
/// is proven against a fixture that breaks it, and then runs once for each module folder on disk.
/// </summary>
public sealed class ModuleOwnershipTests
{
    private const string WireContractAssembly = "ModularMonolith.Contracts";

    /// <summary>One case per module folder, so a new module is checked without an edit here.</summary>
    /// <returns>The names of the module folders.</returns>
    public static IEnumerable<string> ModulesOnDisk() =>
        Directory.GetDirectories(ModulesDirectory()).Select(folder => new DirectoryInfo(folder).Name).Order(StringComparer.Ordinal);

    // ---- R2 domain purity: what the domain may reference, and what it may read ----
    [Test]
    [Arguments("Dapper")]
    [Arguments("Microsoft.Extensions.Logging.Abstractions")]
    [Arguments("ModularMonolith.SharedKernel.Application")]
    [Arguments("ModularMonolith.Modules.Catalog.Contracts")]
    public async Task Domain_references_flags_anything_outside_the_short_list(string reference)
    {
        var violations = ModuleOwnershipRules.CheckDomainReferences("Orders", ["System.Runtime", reference]);

        await Assert.That(violations.Single()).Contains($"'{reference}'");
        await Assert.That(violations.Single()).Contains(ModuleBoundaryRules.DomainPurityRule);
    }

    [Test]
    public async Task Domain_references_accepts_the_runtime_the_result_type_and_the_shared_domain()
    {
        var violations = ModuleOwnershipRules.CheckDomainReferences(
            "Orders",
            ["System.Runtime", "System.Linq", "ErrorOr", "ModularMonolith.SharedKernel.Domain"]);

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task Domain_determinism_flags_the_clock_and_the_file_system()
    {
        // This test assembly plays the broken domain: ImpureFixture below reads both.
        var violations = ModuleOwnershipRules.CheckDomainDeterminism("Orders", typeof(ModuleOwnershipTests).Assembly);

        await Assert.That(violations).Contains(message => message.Contains("System.DateTimeOffset.get_UtcNow"));
        await Assert.That(violations).Contains(message => message.Contains("System.TimeProvider.GetUtcNow"));
        await Assert.That(violations).Contains(message => message.Contains("System.IO.File."));
        await Assert.That(violations.All(message => message.Contains(ModuleBoundaryRules.DomainPurityRule))).IsTrue();
    }

    [Test]
    public async Task Domain_determinism_accepts_a_domain_that_is_given_its_moment() =>
        await Assert.That(ModuleOwnershipRules.CheckDomainDeterminism("Orders", typeof(Entity).Assembly)).IsEmpty();

    [Test]
    [MethodDataSource(nameof(ModulesOnDisk))]
    public async Task Domain_references_the_short_list_and_reads_nothing_from_outside(string module)
    {
        var domain = LayerOfModule(module, "Domain");

        await AssertNoneAsync(ModuleOwnershipRules
            .CheckDomainReferences(module, domain.GetReferencedAssemblies().Select(name => name.Name!))
            .Concat(ModuleOwnershipRules.CheckDomainDeterminism(module, domain)));
    }

    // ---- R9 data ownership ----
    [Test]
    public async Task Data_ownership_flags_a_foreign_key_that_leaves_the_schema()
    {
        var violations = CheckFixture(model =>
        {
            model.Entity<Parent>().ToTable("parents", "shared", table => table.ExcludeFromMigrations());
            model.Entity<Child>().ToTable("children", "orders").HasOne<Parent>().WithMany().HasForeignKey(child => child.ParentId);
        });

        await Assert.That(violations.Single()).Contains("foreign key");
        await Assert.That(violations.Single()).Contains("orders.children");
        await Assert.That(violations.Single()).Contains("shared.parents");
        await Assert.That(violations.Single()).Contains(ModuleOwnershipRules.DataOwnershipRule);
    }

    [Test]
    public async Task Data_ownership_flags_a_table_of_another_module_even_when_it_is_excluded_from_migrations()
    {
        var violations = CheckFixture(model =>
            model.Entity<Parent>().ToTable("products", "catalog", table => table.ExcludeFromMigrations()));

        await Assert.That(violations.Single()).Contains("catalog.products");
    }

    [Test]
    public async Task Data_ownership_flags_a_view_over_another_modules_schema()
    {
        var violations = CheckFixture(model => model.Entity<Parent>().ToView("products", "catalog"));

        await Assert.That(violations.Single()).Contains("catalog.products");
    }

    [Test]
    public async Task Data_ownership_flags_a_shared_table_that_is_not_excluded_from_migrations()
    {
        var violations = CheckFixture(model => model.Entity<Parent>().ToTable("parents", "shared"));

        await Assert.That(violations.Single()).Contains("ExcludeFromMigrations");
    }

    [Test]
    public async Task Data_ownership_accepts_its_own_tables_and_an_excluded_shared_one()
    {
        var violations = CheckFixture(model =>
        {
            model.Entity<Grandparent>().ToTable("shared_things", "shared", table => table.ExcludeFromMigrations());
            model.Entity<Parent>().ToTable("parents", "orders");
            model.Entity<Child>().ToTable("children", "orders").HasOne<Parent>().WithMany().HasForeignKey(child => child.ParentId);
        });

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ModulesOnDisk))]
    public async Task Data_ownership_holds_for_every_context_of_the_module(string module)
    {
        var (schema, otherSchemas) = SchemasSeenFrom(module);
        var contexts = AssembliesOf(module)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsSubclassOf(typeof(DbContext)) && !type.IsAbstract);

        await AssertNoneAsync(contexts.SelectMany(type =>
        {
            using var context = NewContext(type, schema);
            return ModuleOwnershipRules.CheckDataModel(module, schema, otherSchemas, ModelOf(context));
        }));
    }

    // ---- R10 wire contract ----
    [Test]
    public async Task Wire_contract_flags_a_presentation_layer_that_uses_another_modules_folder()
    {
        // The Catalog's own presentation layer plays a module named Orders that borrows from it.
        var violations = ModuleOwnershipRules.CheckWireContract("Orders", "Api", ["Catalog", "Orders"], LayerOfModule("Catalog", "Api"));

        await Assert.That(violations).IsNotEmpty();
        await Assert.That(violations.All(message => message.Contains("ProductsController")
            && message.Contains(ModuleOwnershipRules.WireContractRule))).IsTrue();
    }

    [Test]
    public async Task Wire_contract_flags_a_layer_below_the_presentation_that_uses_even_its_own_folder()
    {
        var violations = ModuleOwnershipRules.CheckWireContract("Catalog", "Application", ["Catalog", "Orders"], LayerOfModule("Catalog", "Api"));

        await Assert.That(violations).IsNotEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ModulesOnDisk))]
    public async Task Wire_contract_holds_for_every_layer_of_the_module(string module)
    {
        var folders = ContractFolders();

        await AssertNoneAsync(AssembliesOf(module).SelectMany(assembly =>
            ModuleOwnershipRules.CheckWireContract(module, LayerOf(assembly), folders, assembly)));
    }

    // ---- R11 SQL over another module's schema ----
    [Test]
    [Arguments("SELECT * FROM catalog.products")]
    [Arguments("select 1 from \"catalog\".\"products\"")]
    [Arguments("UPDATE Catalog.products SET x = 1")]
    [Arguments("SELECT o.x FROM orders.orders o JOIN catalog.products p ON p.y = o.y")]
    public async Task Foreign_sql_flags_a_statement_that_names_another_modules_schema(string sql)
    {
        var violations = ModuleOwnershipRules.CheckSql("Orders", ["catalog"], [sql]);

        await Assert.That(violations.Single()).Contains("'catalog'");
        await Assert.That(violations.Single()).Contains(ModuleOwnershipRules.ForeignSqlRule);
    }

    [Test]
    [Arguments("SELECT * FROM orders.orders")]
    [Arguments("Catalog.ProductNotFound")]
    [Arguments("Select a product from the catalog.")]
    [Arguments("SELECT x FROM orders.mycatalog.y")]
    public async Task Foreign_sql_accepts_its_own_schema_and_plain_text(string text) =>
        await Assert.That(ModuleOwnershipRules.CheckSql("Orders", ["catalog"], [text])).IsEmpty();

    [Test]
    public async Task Foreign_sql_reads_the_literals_of_a_compiled_module()
    {
        // The Catalog's own migration names catalog.products, so it breaks the rule under another name.
        var infrastructure = LayerOfModule("Catalog", "Infrastructure");

        var violations = ModuleOwnershipRules.CheckSql("Orders", ["catalog"], ModuleOwnershipRules.LiteralsOf(infrastructure));

        await Assert.That(violations).IsNotEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ModulesOnDisk))]
    public async Task Foreign_sql_holds_for_every_layer_of_the_module(string module)
    {
        var (_, otherSchemas) = SchemasSeenFrom(module);

        await AssertNoneAsync(AssembliesOf(module).SelectMany(assembly =>
            ModuleOwnershipRules.CheckSql(module, otherSchemas, ModuleOwnershipRules.LiteralsOf(assembly))));
    }

    // ---- every module is looked at ----

    /// <summary>
    /// The cases above come from the folders, and the code they read comes from discovery. A folder
    /// that discovery does not see would otherwise pass every rule unread.
    /// </summary>
    /// <param name="module">The module folder.</param>
    /// <returns>The running test.</returns>
    [Test]
    [MethodDataSource(nameof(ModulesOnDisk))]
    public async Task Every_project_of_a_module_folder_is_discovered(string module)
    {
        string[] projects = [
            .. ModuleBoundaryRules.ProjectDependencies(ModulesDirectory()).Keys
                .Where(project => project.Split('.')[^2] == module)
        ];

        await Assert.That(projects).IsNotEmpty();
        await Assert.That(AssembliesOf(module).Select(assembly => assembly.GetName().Name!)).IsEquivalentTo(projects);
    }

    // ---- helpers ----
    private static async Task AssertNoneAsync(IEnumerable<string> found)
    {
        string[] violations = [.. found];
        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    /// <summary>The schema a module owns, and the schemas that belong to the others.</summary>
    private static (string Own, string[] Others) SchemasSeenFrom(string module)
    {
        var schemas = ModuleDiscovery.DiscoverAssemblies()
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsAssignableTo(typeof(IModule)) && !type.IsAbstract)
            .ToDictionary(type => ModuleOf(type.Assembly), type => ((IModule)Activator.CreateInstance(type)!).Schema);

        return (schemas[module], [.. schemas.Where(entry => entry.Key != module).Select(entry => entry.Value)]);
    }

    private static Assembly[] AssembliesOf(string module) =>
        [.. ModuleDiscovery.DiscoverAssemblies().Where(assembly => ModuleOf(assembly) == module)];

    private static Assembly LayerOfModule(string module, string layer) =>
        AssembliesOf(module).Single(assembly => LayerOf(assembly) == layer);

    private static string ModuleOf(Assembly assembly) => assembly.GetName().Name!.Split('.')[^2];

    private static string LayerOf(Assembly assembly) => assembly.GetName().Name!.Split('.')[^1];

    private static string ModulesDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ModularMonolith.slnx")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(
            dir?.FullName ?? throw new InvalidOperationException("Repository root not found."), "src", "Modules");
    }

    private static string[] ContractFolders() =>
    [
        .. System.Reflection.Assembly.Load(WireContractAssembly).GetExportedTypes()
            .Select(type => type.Namespace![(WireContractAssembly.Length + 1)..].Split('.')[0])
            .Distinct(StringComparer.Ordinal)
    ];

    private static DbContext NewContext(Type contextType, string schema)
    {
        var builder = (DbContextOptionsBuilder)Activator.CreateInstance(
            typeof(DbContextOptionsBuilder<>).MakeGenericType(contextType))!;
        ModuleDataAccess.ConfigureOptions(builder, DesignTimeConnection.Placeholder, schema);
        return (DbContext)Activator.CreateInstance(contextType, builder.Options)!;
    }

    // The model the application runs with drops what only a migration needs, so read the full one.
    private static IModel ModelOf(DbContext context) => context.GetService<IDesignTimeModel>().Model;

    private static IReadOnlyList<string> CheckFixture(Action<ModelBuilder> configure)
    {
        var builder = new DbContextOptionsBuilder<FixtureContext>();
        ModuleDataAccess.ConfigureOptions(builder, DesignTimeConnection.Placeholder, "orders");

        // Each fixture is its own model, and EF Core caches one model per context type.
        builder.EnableServiceProviderCaching(false);
        using var context = new FixtureContext(builder.Options, configure);
        return ModuleOwnershipRules.CheckDataModel("Orders", "orders", ["catalog"], ModelOf(context));
    }

    /// <summary>What a domain type must not do: read the clock and the disk.</summary>
    private static class ImpureFixture
    {
        public static bool Read(TimeProvider time) =>
            DateTimeOffset.UtcNow > time.GetUtcNow() && File.Exists("anything");
    }

    private sealed class FixtureContext(DbContextOptions<FixtureContext> options, Action<ModelBuilder> configure)
        : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => configure(modelBuilder);
    }

    private sealed class Grandparent
    {
        public Guid Id { get; set; }
    }

    private sealed class Parent
    {
        public Guid Id { get; set; }
    }

    private sealed class Child
    {
        public Guid Id { get; set; }

        public Guid ParentId { get; set; }
    }
}
