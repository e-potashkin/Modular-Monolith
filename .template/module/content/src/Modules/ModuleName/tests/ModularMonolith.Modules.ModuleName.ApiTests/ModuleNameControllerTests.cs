using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModularMonolith.Modules.ModuleName.Api;
using ModularMonolith.SharedKernel.Api.Controllers;

namespace ModularMonolith.Modules.ModuleName.ApiTests;

public sealed class ModuleNameControllerTests
{
    [Test]
    public async Task Controller_is_built_on_the_shared_base_controller()
    {
        await Assert.That(typeof(ModuleNameController).BaseType).IsEqualTo(typeof(ApiController));
    }

    [Test]
    public async Task Controller_does_not_opt_out_of_authorization()
    {
        var onType = typeof(ModuleNameController).GetCustomAttributes<AllowAnonymousAttribute>(inherit: true);
        var onActions = typeof(ModuleNameController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .SelectMany(m => m.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true));

        await Assert.That(onType.Any()).IsFalse();
        await Assert.That(onActions.Any()).IsFalse();
    }

    [Test]
    public async Task Controller_exposes_a_post_action()
    {
        var posts = typeof(ModuleNameController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpPostAttribute>().Any());

        await Assert.That(posts.Any()).IsTrue();
    }
}
