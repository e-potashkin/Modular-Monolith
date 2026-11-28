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
    public async Task Example_controller_opts_out_of_authorization_so_it_is_callable()
    {
        // The skeleton supplies no authentication scheme, so an inherited [Authorize] would make
        // the sample uncallable. The opt-out is the sample's, not the base controller's: it goes
        // when the sample does, and a real endpoint inherits the closed default.
        var onType = typeof(ModuleNameController).GetCustomAttributes<AllowAnonymousAttribute>(inherit: false);

        await Assert.That(onType.Any()).IsTrue();
    }

    [Test]
    public async Task Base_controller_still_requires_an_authenticated_caller()
    {
        var onBase = typeof(ApiController).GetCustomAttributes<AuthorizeAttribute>(inherit: true);

        await Assert.That(onBase.Any()).IsTrue();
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
