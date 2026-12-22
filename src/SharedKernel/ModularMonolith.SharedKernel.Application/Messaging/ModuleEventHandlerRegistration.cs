namespace ModularMonolith.SharedKernel.Application.Messaging;

/// <summary>
/// Names one module-event handler without building it, so the event bus can build each handler in a
/// scope of its own.
/// </summary>
/// <param name="EventType">The module event handled.</param>
/// <param name="HandlerType">The handler, registered under its own type.</param>
public sealed record ModuleEventHandlerRegistration(Type EventType, Type HandlerType);
