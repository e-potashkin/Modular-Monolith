// SA1649 asks for one type per file named after it. These files deliberately group a few
// small, closely related contracts that are read together. The rule still applies
// everywhere else; remove this suppression if the group is ever split.
#pragma warning disable SA1649
namespace ModularMonolith.SharedKernel.Application.Messaging;

/// <summary>
/// A fact published for other modules to react to. Integration events cross a module boundary,
/// so they carry only data another module is allowed to know about.
/// </summary>
public interface IIntegrationEvent
{
    /// <summary>Identifies this occurrence.</summary>
    Guid Id { get; }

    /// <summary>When the fact occurred, in UTC.</summary>
    DateTimeOffset OccurredOn { get; }
}

/// <summary>Publishes integration events to the other modules.</summary>
public interface IEventBus
{
    /// <summary>Publishes an integration event.</summary>
    /// <typeparam name="T">The event published.</typeparam>
    /// <param name="integrationEvent">The event to publish.</param>
    /// <param name="cancellationToken">Observed while publishing.</param>
    /// <returns>A task that completes once the event has been handed to the transport.</returns>
    Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent;
}
