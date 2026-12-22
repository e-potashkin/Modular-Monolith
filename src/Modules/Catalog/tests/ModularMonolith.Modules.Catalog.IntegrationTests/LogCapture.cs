using Microsoft.Extensions.Logging;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

/// <summary>Collects every log entry so a test can look for what must not be in one.</summary>
internal sealed class LogCapture : ILoggerProvider
{
    private readonly List<Entry> _entries = [];

    public IReadOnlyList<Entry> Entries => _entries;

    /// <summary>Forgets what was logged so far, so a test can look at one step alone.</summary>
    public void Clear()
    {
        lock (_entries)
        {
            _entries.Clear();
        }
    }

    public ILogger CreateLogger(string categoryName) => new Sink(categoryName, _entries);

    public void Dispose()
    {
    }

    /// <summary>One entry. <paramref name="Everything"/> joins the message, every structured value and the exception.</summary>
    internal sealed record Entry(string Category, LogLevel Level, string Everything);

    private sealed class Sink(string category, List<Entry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var parts = new List<string> { formatter(state, exception) };
            if (state is IEnumerable<KeyValuePair<string, object?>> values)
            {
                parts.AddRange(values.Select(pair => $"{pair.Key}={pair.Value}"));
            }

            if (exception is not null)
            {
                parts.Add(exception.ToString());
            }

            lock (entries)
            {
                entries.Add(new Entry(category, logLevel, string.Join(" | ", parts)));
            }
        }
    }
}
