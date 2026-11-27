using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Domain.Abstractions;
using NetArchTest.Rules;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// The boundary rules, enforced. Project references already stop a layer referencing one above
/// it; these tests cover the rules a project reference cannot express.
/// </summary>
public sealed class LayeringTests
{
    private const string DomainAssembly = "ModularMonolith.SharedKernel.Domain";
    private const string ApplicationAssembly = "ModularMonolith.SharedKernel.Application";
    private const string InfrastructureAssembly = "ModularMonolith.SharedKernel.Infrastructure";
    private const string ApiAssembly = "ModularMonolith.SharedKernel.Api";

    [Test]
    public async Task Domain_depends_on_no_other_layer()
    {
        var result = Types.InAssembly(typeof(Entity).Assembly)
            .Should()
            .NotHaveDependencyOnAny(ApplicationAssembly, InfrastructureAssembly, ApiAssembly)
            .GetResult();

        await Assert.That(result.IsSuccessful).IsTrue()
            .Because(Describe(result));
    }

    [Test]
    public async Task Domain_does_not_depend_on_the_mediator_library()
    {
        // The domain raises events through its own interface; the application layer adapts them.
        // Keeping the mediator out of the domain is what makes that library replaceable.
        var result = Types.InAssembly(typeof(Entity).Assembly)
            .Should()
            .NotHaveDependencyOn("MediatR")
            .GetResult();

        await Assert.That(result.IsSuccessful).IsTrue()
            .Because(Describe(result));
    }

    [Test]
    public async Task Application_does_not_depend_on_infrastructure_or_api()
    {
        var result = Types.InAssembly(typeof(ICommand).Assembly)
            .Should()
            .NotHaveDependencyOnAny(InfrastructureAssembly, ApiAssembly)
            .GetResult();

        await Assert.That(result.IsSuccessful).IsTrue()
            .Because(Describe(result));
    }

    [Test]
    public async Task Domain_does_not_depend_on_entity_framework()
    {
        var result = Types.InAssembly(typeof(Entity).Assembly)
            .Should()
            .NotHaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        await Assert.That(result.IsSuccessful).IsTrue()
            .Because(Describe(result));
    }

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        result.IsSuccessful
            ? "no violations"
            : "violating types: " + string.Join(", ", result.FailingTypeNames ?? []);
}
