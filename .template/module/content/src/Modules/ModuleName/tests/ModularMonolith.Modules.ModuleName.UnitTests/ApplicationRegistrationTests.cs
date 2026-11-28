using ErrorOr;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.ModuleName.Application;
using ModularMonolith.SharedKernel.Application;

namespace ModularMonolith.Modules.ModuleName.UnitTests;

/// <summary>
/// What the module's application layer contributes to the container. The mediator, its pipeline
/// behaviours and the validators are not part of it: the host registers those once, for every
/// module assembly discovery found.
/// </summary>
public sealed class ApplicationRegistrationTests
{
    [Test]
    public async Task The_modules_handler_is_registered_once_the_host_has_registered_the_mediator()
    {
        var services = new ServiceCollection();
        services.AddSharedApplication(typeof(PlaceEntityNameCommand).Assembly);
        services.AddApplication();

        var handler = services.SingleOrDefault(descriptor =>
            descriptor.ServiceType == typeof(IRequestHandler<PlaceEntityNameCommand, ErrorOr<Guid>>));

        await Assert.That(handler).IsNotNull();
        await Assert.That(handler!.ImplementationType).IsEqualTo(typeof(PlaceEntityNameCommandHandler));
    }

    [Test]
    public async Task The_module_registers_no_pipeline_behaviour_of_its_own()
    {
        var services = new ServiceCollection();

        services.AddApplication();

        await Assert.That(services.Where(d => d.ServiceType == typeof(IPipelineBehavior<,>))).IsEmpty();
    }
}
