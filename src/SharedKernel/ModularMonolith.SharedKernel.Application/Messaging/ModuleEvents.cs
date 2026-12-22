// SA1649 asks for one type per file named after it. These files deliberately group a few
// small, closely related contracts that are read together. The rule still applies
// everywhere else; remove this suppression if the group is ever split.
#pragma warning disable SA1649
namespace ModularMonolith.SharedKernel.Application.Messaging;

/// <summary>
/// Publishes a module event: a small fact another module of this process may react to. A module
/// event is a plain record in the publishing module's <c>Contracts</c> project, with no marker
/// interface, so that project needs no reference.
/// </summary>
public interface IEventBus
{
    /// <summary>
    /// Hands a module event over and returns. It does not wait for a handler, and a handler that
    /// fails does not reach the publisher. Nothing is stored: an event still waiting when the
    /// process stops is lost. Publish after the change is committed.
    /// </summary>
    /// <typeparam name="T">The module event published.</typeparam>
    /// <param name="moduleEvent">The module event to publish.</param>
    /// <param name="cancellationToken">Observed while handing the event over.</param>
    /// <returns>A task that completes once the event has been handed over.</returns>
    Task PublishAsync<T>(T moduleEvent, CancellationToken cancellationToken = default)
        where T : class;
}

/// <summary>
/// Reacts to a module event, in a scope of its own and outside the publisher's request. The shared
/// kernel registers every implementation it finds in the module assemblies.
/// <para>
/// Only that assembly scan registers a handler. A handler added to the service collection by hand
/// never runs, and nothing reports it. The scan skips an open generic handler.
/// </para>
/// </summary>
/// <typeparam name="T">The module event handled.</typeparam>
public interface IModuleEventHandler<in T>
    where T : class
{
    /// <summary>Reacts to one module event. A failure is logged and never retried.</summary>
    /// <param name="moduleEvent">The module event.</param>
    /// <param name="cancellationToken">Cancelled when the process stops.</param>
    /// <returns>A task that completes when the reaction is done.</returns>
    Task HandleAsync(T moduleEvent, CancellationToken cancellationToken);
}
