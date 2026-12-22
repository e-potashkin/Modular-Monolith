using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Application.Persistence;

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
    public async Task No_module_registers_shared_application_services()
    {
        await using var factory = new WebApplicationFactory<Program>();
        var configuration = new ConfigurationBuilder().Build();

        var offenders = new List<string>();
        foreach (var module in factory.Services.GetServices<IModule>())
        {
            var services = new ServiceCollection();
            module.RegisterServices(services, configuration);

            // Not the behaviours alone: a module calling AddMediatR directly registers IMediator,
            // ISender and its handlers while registering no behaviour at all, which is the
            // regression this guard exists to stop.
            var shared = services
                .Where(descriptor => IsSharedApplicationService(descriptor.ServiceType))
                .Select(descriptor => descriptor.ServiceType.Name)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            offenders.AddRange(shared.Select(name => $"{module.Name} registers {name}"));
        }

        await Assert.That(offenders).IsEmpty();
    }

    /// <summary>
    /// The container keeps the last registration of a service. Two modules that both register the
    /// shared <see cref="IUnitOfWork"/> therefore leave one of them saving the other's context: its
    /// command answers success and stores nothing. Each module registers an interface of its own.
    /// </summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Each_module_saves_through_a_unit_of_work_of_its_own()
    {
        await using var factory = new WebApplicationFactory<Program>();
        var configuration = new ConfigurationBuilder().Build();

        var registered = new List<string>();
        foreach (var module in factory.Services.GetServices<IModule>())
        {
            var services = new ServiceCollection();
            module.RegisterServices(services, configuration);
            registered.AddRange(services
                .Select(descriptor => descriptor.ServiceType)
                .Where(type => type.IsInterface && type.IsAssignableTo(typeof(IUnitOfWork)))
                .Select(type => type.Name));
        }

        await Assert.That(registered).IsNotEmpty();
        await Assert.That(registered).DoesNotContain(nameof(IUnitOfWork));
        await Assert.That(registered.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(registered.Count);
    }

    private static bool IsSharedApplicationService(Type serviceType)
    {
        if (serviceType == typeof(IMediator) || serviceType == typeof(ISender))
        {
            return true;
        }

        if (!serviceType.IsGenericType)
        {
            return false;
        }

        var definition = serviceType.GetGenericTypeDefinition();

        return definition == typeof(IPipelineBehavior<,>)
            || definition == typeof(IValidator<>)
            || definition == typeof(IRequestHandler<,>);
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
