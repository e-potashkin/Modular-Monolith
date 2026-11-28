using Microsoft.Extensions.Logging;

namespace ModularMonolith.SharedKernel.Tests.Behaviors;

/// <summary>One log call: its level and the values that were passed as structured state.</summary>
/// <param name="Level">The level it was logged at.</param>
/// <param name="State">The structured values, by name.</param>
public sealed record LogEntry(LogLevel Level, IReadOnlyDictionary<string, object?> State);

/// <summary>
/// Captures the structured values a behaviour logs. The tests assert on those values, never on a
/// rendered message: what matters is which values the code chose to pass.
/// </summary>
/// <typeparam name="T">The category.</typeparam>
public sealed class RecordingLogger<T> : ILogger<T>
{
    private readonly List<LogEntry> _entries = [];

    /// <summary>Everything logged so far.</summary>
    public IReadOnlyList<LogEntry> Entries => _entries;

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc />
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var values = state is IReadOnlyList<KeyValuePair<string, object?>> pairs
            ? pairs.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
            : new Dictionary<string, object?>(StringComparer.Ordinal);

        _entries.Add(new LogEntry(logLevel, values));
    }
}
