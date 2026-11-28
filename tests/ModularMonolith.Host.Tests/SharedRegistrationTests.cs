using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.Host.Tests;

/// <summary>
/// The host registers the mediator, its pipeline behaviours and the validators once, for every
/// module assembly discovery found. A module that registers them again is relying on the
/// container and the two libraries to discard the second registration — see
/// <c>.claude/rules/csharp.md</c>, "Never register the mediator in a module".
/// </summary>
public sealed class SharedRegistrationTests
{
    [Test]
    public async Task No_module_registers_the_mediator_pipeline()
    {
        await using var factory = new WebApplicationFactory<Program>();
        var configuration = new ConfigurationBuilder().Build();

        var offenders = new List<string>();
        foreach (var module in factory.Services.GetServices<IModule>())
        {
            var services = new ServiceCollection();
            module.RegisterServices(services, configuration);

            if (services.Any(descriptor => descriptor.ServiceType == typeof(IPipelineBehavior<,>)))
            {
                offenders.Add(module.Name);
            }
        }

        await Assert.That(offenders).IsEmpty();
    }

    [Test]
    public async Task No_validator_is_registered_more_than_once()
    {
        var duplicates = Duplicates(
            HostServices(),
            descriptor => descriptor.ServiceType.IsGenericType
                && descriptor.ServiceType.GetGenericTypeDefinition() == typeof(IValidator<>),
            descriptor => descriptor.ServiceType.ToString());

        await Assert.That(duplicates).IsEmpty();
    }

    [Test]
    public async Task No_pipeline_behaviour_is_registered_more_than_once()
    {
        var duplicates = Duplicates(
            HostServices(),
            descriptor => descriptor.ServiceType == typeof(IPipelineBehavior<,>),
            descriptor => (descriptor.ImplementationType ?? descriptor.ServiceType).ToString());

        await Assert.That(duplicates).IsEmpty();
    }

    private static List<string> Duplicates(
        IServiceCollection services,
        Func<ServiceDescriptor, bool> matches,
        Func<ServiceDescriptor, string> key) =>
        [.. services.Where(matches).GroupBy(key).Where(group => group.Count() > 1).Select(group => group.Key)];

    /// <summary>The real host's service collection, captured as the host builds it.</summary>
    private static IServiceCollection HostServices()
    {
        IServiceCollection? captured = null;

        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.ConfigureServices(services => captured = services));

        _ = factory.Services;

        return captured ?? throw new InvalidOperationException("The host's service collection was not captured.");
    }
}
