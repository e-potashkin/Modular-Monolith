using System.Threading.Channels;
using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.SharedKernel.Infrastructure.Messaging;

/// <summary>
/// Carries module events inside one process on an unbounded channel. Publishing writes and
/// returns; <see cref="ModuleEventReader"/> is the one reader.
/// </summary>
public sealed class InMemoryEventBus : IEventBus
{
    private readonly Channel<object> _channel =
        Channel.CreateUnbounded<object>(new UnboundedChannelOptions { SingleReader = true });

    /// <summary>The events waiting for the reader.</summary>
    internal ChannelReader<object> Reader => _channel.Reader;

    /// <inheritdoc />
    public Task PublishAsync<T>(T moduleEvent, CancellationToken cancellationToken = default)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(moduleEvent);

        return _channel.Writer.WriteAsync(moduleEvent, cancellationToken).AsTask();
    }
}
