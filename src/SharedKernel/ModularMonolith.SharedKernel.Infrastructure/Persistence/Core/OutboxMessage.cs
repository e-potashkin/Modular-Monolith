namespace ModularMonolith.SharedKernel.Infrastructure.Persistence.Core;

/// <summary>
/// An integration event written in the same transaction as the state change that produced it,
/// and published afterwards. This is what makes "state changed" and "event published" one fact
/// rather than two that can disagree.
/// </summary>
public sealed class OutboxMessage
{
    /// <summary>Identifies the message.</summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>The event's .NET type name, used to deserialize the payload.</summary>
    public required string Type { get; set; }

    /// <summary>The serialized event.</summary>
    public required string Payload { get; set; }

    /// <summary>When the event occurred, in UTC.</summary>
    public DateTimeOffset OccurredOn { get; set; }

    /// <summary>When the event was published, or <see langword="null"/> while it is pending.</summary>
    public DateTimeOffset? ProcessedOn { get; set; }

    /// <summary>The failure recorded on the last publish attempt, if any.</summary>
    public string? Error { get; set; }
}
