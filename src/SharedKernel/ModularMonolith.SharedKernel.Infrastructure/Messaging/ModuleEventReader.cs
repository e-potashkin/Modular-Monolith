using System.Reflection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.SharedKernel.Infrastructure.Messaging;

/// <summary>
/// Delivers module events one after another, each in a new scope, to every registered handler. A
/// handler that fails is logged and not retried; the next handler and the next event still run.
/// </summary>
/// <param name="bus">The event bus whose events are delivered.</param>
/// <param name="scopes">Opens the scope each event is handled in.</param>
/// <param name="logger">Records a failed reaction.</param>
public sealed class ModuleEventReader(
    InMemoryEventBus bus,
    IServiceScopeFactory scopes,
    ILogger<ModuleEventReader> logger) : BackgroundService
{
    // An event is held as object, so its handler type is only known at run time. Closing one
    // generic method keeps the handler list and the HandleAsync call statically typed.
    private static readonly MethodInfo DeliverTypedDefinition = typeof(ModuleEventReader)
        .GetMethod(nameof(DeliverTypedAsync), BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var moduleEvent in bus.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            // ReadAllAsync keeps handing over what is already buffered after a cancellation. An
            // event still waiting when the host stops is lost, not half-run on a cancelled token.
            stoppingToken.ThrowIfCancellationRequested();

            await ((Task)DeliverTypedDefinition
                .MakeGenericMethod(moduleEvent.GetType())
                .Invoke(this, [moduleEvent, stoppingToken])!).ConfigureAwait(false);
        }
    }

    private async Task DeliverTypedAsync<T>(T moduleEvent, CancellationToken stoppingToken)
        where T : class
    {
        await using var scope = scopes.CreateAsyncScope();

        IModuleEventHandler<T>[] handlers;
        try
        {
            handlers = [.. scope.ServiceProvider.GetServices<IModuleEventHandler<T>>()];
        }
        catch (Exception exception)
        {
            // No handler instance exists yet, so the handler contract is the only name to give.
            LogFailure(typeof(T), typeof(IModuleEventHandler<T>), exception);
            return;
        }

        foreach (var handler in handlers)
        {
            try
            {
                await handler.HandleAsync(moduleEvent, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                LogFailure(typeof(T), handler.GetType(), exception);
            }
        }
    }

    // Type names only. The exception's message can quote the event's content.
    private void LogFailure(Type eventType, Type handlerType, Exception exception) =>
        ModuleEventReaderLogMessages.ReactionFailed(
            logger, eventType.Name, handlerType.Name, exception.GetType().Name);
}
