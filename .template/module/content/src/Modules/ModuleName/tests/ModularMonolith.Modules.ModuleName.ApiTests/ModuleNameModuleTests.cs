using ModularMonolith.Modules.ModuleName.Api;

namespace ModularMonolith.Modules.ModuleName.ApiTests;

public sealed class ModuleNameModuleTests
{
    [Test]
    public async Task Name_is_the_module_name()
    {
        var module = new ModuleNameModule();

        await Assert.That(module.Name).IsEqualTo("ModuleName");
    }

    [Test]
    public async Task Schema_is_the_lower_cased_name()
    {
        var module = new ModuleNameModule();

        await Assert.That(module.Schema).IsEqualTo("ModuleName".ToLowerInvariant());
    }
}
