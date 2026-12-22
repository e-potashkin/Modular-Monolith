using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Catalog.Application;

namespace ModularMonolith.Modules.Catalog.UnitTests;

/// <summary>
/// What the module's application layer contributes to the container. The mediator, its pipeline
/// behaviours and the validators are not part of it: the host registers those once, for every
/// module assembly discovery found.
/// </summary>
public sealed class ApplicationRegistrationTests
{
    [Test]
    public async Task The_module_registers_no_shared_application_service_of_its_own()
    {
        var services = new ServiceCollection();

        services.AddApplication();

        // The mediator and the validators included, not only the behaviours: a module calling
        // AddMediatR registers IMediator and ISender while registering no behaviour at all.
        var shared = services
            .Where(d => d.ServiceType == typeof(IMediator)
                || d.ServiceType == typeof(ISender)
                || (d.ServiceType.IsGenericType && d.ServiceType.GetGenericTypeDefinition() is var definition
                    && (definition == typeof(IPipelineBehavior<,>)
                        || definition == typeof(IValidator<>)
                        || definition == typeof(IRequestHandler<,>))))
            .Select(d => d.ServiceType.Name)
            .ToList();

        await Assert.That(shared).IsEmpty();
    }
}
