namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// The isolation rule must read what a module project *declares*, not what the compiler kept.
/// GetReferencedAssemblies lists only assemblies whose types are used, so a forbidden project
/// reference that is not yet used disappears from it — the blind spot ADR-0002 names as the
/// reason discovery reads the dependency manifest.
/// </summary>
public sealed class ModuleReferenceReadingTests
{
    private readonly List<string> _directories = [];

    /// <summary>Removes the directories the fixtures created, so a run leaves nothing behind.</summary>
    [After(Test)]
    public void CleanUp()
    {
        foreach (var directory in _directories)
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
                // A leftover temporary directory is not worth failing a passing test over.
            }
        }

        _directories.Clear();
    }

    [Test]
    public async Task A_declared_but_unused_reference_to_another_modules_internals_is_read()
    {
        var modules = NewModulesDirectory();
        WriteProject(
            modules,
            "Orders",
            "ModularMonolith.Modules.Orders.Application",
            @"..\..\Billing\ModularMonolith.Modules.Billing.Domain\ModularMonolith.Modules.Billing.Domain.csproj");

        var dependencies = ModuleBoundaryRules.ProjectDependencies(modules);
        var violations = ModuleBoundaryRules.CheckIsolation(dependencies);

        await Assert.That(violations).Count().IsEqualTo(1);
        await Assert.That(violations[0]).Contains("Billing.Domain");
        await Assert.That(violations[0]).Contains(ModuleBoundaryRules.IsolationRule);
    }

    [Test]
    public async Task Another_modules_contracts_are_read_and_allowed()
    {
        var modules = NewModulesDirectory();
        WriteProject(
            modules,
            "Orders",
            "ModularMonolith.Modules.Orders.Application",
            @"..\..\Billing\ModularMonolith.Modules.Billing.Contracts\ModularMonolith.Modules.Billing.Contracts.csproj");

        var violations = ModuleBoundaryRules.CheckIsolation(ModuleBoundaryRules.ProjectDependencies(modules));

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task A_modules_test_project_is_not_a_module_project()
    {
        var modules = NewModulesDirectory();
        var tests = Path.Combine(modules, "Orders", "tests", "ModularMonolith.Modules.Orders.UnitTests");
        Directory.CreateDirectory(tests);
        File.WriteAllText(
            Path.Combine(tests, "ModularMonolith.Modules.Orders.UnitTests.csproj"),
            Project(@"..\..\..\Billing\ModularMonolith.Modules.Billing.Domain\ModularMonolith.Modules.Billing.Domain.csproj"));

        var dependencies = ModuleBoundaryRules.ProjectDependencies(modules);

        await Assert.That(dependencies).IsEmpty();
    }

    private static void WriteProject(string modulesDirectory, string module, string project, params string[] references)
    {
        var directory = Path.Combine(modulesDirectory, module, project);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, project + ".csproj"), Project(references));
    }

    private static string Project(params string[] references) =>
        $"""
         <Project Sdk="Microsoft.NET.Sdk">
           <ItemGroup>
         {string.Join(Environment.NewLine, references.Select(r => $"    <ProjectReference Include=\"{r}\" />"))}
           </ItemGroup>
         </Project>
         """;

    private string NewModulesDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "module-boundary-" + Guid.CreateVersion7().ToString("N"));
        Directory.CreateDirectory(path);
        _directories.Add(path);

        return path;
    }
}
