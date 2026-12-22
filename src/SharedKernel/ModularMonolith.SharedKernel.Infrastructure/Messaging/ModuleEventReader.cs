using System.Reflection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.SharedKernel.Infrastructure.Messaging;

/// <summary>
/// Delivers module events one after another to every registered handler, each handler in a new scope.
/// A handler that fails is logged and not retried; the next handler and the next event still run.
/// </summary>
/// <param name="bus">The event bus whose events are delivered.</param>
/// <param name="handlers">Names every registered handler.</param>
/// <param name="scopes">Opens the scope each handler runs in.</param>
/// <param name="logger">Records a failed reaction.</param>
public sealed class ModuleEventReader(
    InMemoryEventBus bus,
    IEnumerable<ModuleEventHandlerRegistration> handlers,
    IServiceScopeFactory scopes,
    ILogger<ModuleEventReader> logger) : BackgroundService
{
    // An event is held as object, so its handler type is only known at run time. Closing one
    // generic method keeps the HandleAsync call statically typed.
    private static readonly MethodInfo DeliverTypedDefinition = typeof(ModuleEventReader)
        .GetMethod(nameof(DeliverTypedAsync), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly ModuleEventHandlerRegistration[] _handlers = [.. handlers];

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var moduleEvent in bus.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            // ReadAllAsync keeps handing over what is already buffered after a cancellation. An
            // event still waiting when the host stops is lost, not half-run on a cancelled token.
            stoppingToken.ThrowIfCancellationRequested();

            var eventType = moduleEvent.GetType();
            var deliver = DeliverTypedDefinition.MakeGenericMethod(eventType);
            foreach (var registration in _handlers.Where(handler => handler.EventType == eventType))
            {
                await ((Task)deliver.Invoke(this, [moduleEvent, registration.HandlerType, stoppingToken])!)
                    .ConfigureAwait(false);
            }
        }
    }

    // Everything one handler needs happens inside the try: opening its scope, building it, running
    // it and ending the scope. A failure in any of them is that handler's own.
    private async Task DeliverTypedAsync<T>(T moduleEvent, Type handlerType, CancellationToken stoppingToken)
        where T : class
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var handler = (IModuleEventHandler<T>)scope.ServiceProvider.GetRequiredService(handlerType);
            await handler.HandleAsync(moduleEvent, stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogFailure(typeof(T), handlerType, exception);
        }
    }

    // Type names only. The exception's message can quote the event's content.
    private void LogFailure(Type eventType, Type handlerType, Exception exception) =>
        ModuleEventReaderLogMessages.ReactionFailed(
            logger, eventType.Name, handlerType.Name, exception.GetType().Name);
}
