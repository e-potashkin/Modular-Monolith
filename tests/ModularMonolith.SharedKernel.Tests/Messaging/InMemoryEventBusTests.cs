using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Infrastructure;
using ModularMonolith.SharedKernel.Infrastructure.Messaging;
using ModularMonolith.SharedKernel.Tests.Behaviors;

namespace ModularMonolith.SharedKernel.Tests.Messaging;

/// <summary>A module event with a value that must never reach a log entry.</summary>
/// <param name="Secret">The content.</param>
public sealed record GadgetRetired(string Secret);

/// <summary>A module event nobody handles.</summary>
public sealed record GadgetIgnored;

/// <summary>What the test handlers saw, and what they should do about it.</summary>
public sealed class ReactionProbe
{
    private readonly Channel<(string Handler, string Secret, Guid Scope)> _seen =
        Channel.CreateUnbounded<(string Handler, string Secret, Guid Scope)>();

    public Func<string, Task>? OnFirst { get; set; }

    public void Record(string handler, string secret, Guid scope) => _seen.Writer.TryWrite((handler, secret, scope));

    /// <summary>Waits for the next delivery, for at most the five seconds the module event is allowed.</summary>
    /// <returns>The delivery.</returns>
    public async Task<(string Handler, string Secret, Guid Scope)> NextAsync()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        return await _seen.Reader.ReadAsync(limit.Token);
    }

    public bool TryNext(out (string Handler, string Secret, Guid Scope) seen) => _seen.Reader.TryRead(out seen);
}

/// <summary>One per scope, so two handlers can show whether they share one.</summary>
public sealed class ScopeMark
{
    public Guid Id { get; } = Guid.CreateVersion7();
}

/// <summary>The first handler. It runs the probe's action, which can block or throw.</summary>
/// <param name="probe">Records the delivery.</param>
/// <param name="mark">Identifies the scope.</param>
public sealed class FirstGadgetHandler(ReactionProbe probe, ScopeMark mark) : IModuleEventHandler<GadgetRetired>
{
    public async Task HandleAsync(GadgetRetired moduleEvent, CancellationToken cancellationToken)
    {
        if (probe.OnFirst is { } action)
        {
            await action(moduleEvent.Secret);
        }

        probe.Record("first", moduleEvent.Secret, mark.Id);
    }
}

/// <summary>The second handler, which only records.</summary>
/// <param name="probe">Records the delivery.</param>
/// <param name="mark">Identifies the scope.</param>
public sealed class SecondGadgetHandler(ReactionProbe probe, ScopeMark mark) : IModuleEventHandler<GadgetRetired>
{
    public Task HandleAsync(GadgetRetired moduleEvent, CancellationToken cancellationToken)
    {
        probe.Record("second", moduleEvent.Secret, mark.Id);
        return Task.CompletedTask;
    }
}

/// <summary>A module event whose first two handlers fail outside their own <c>HandleAsync</c>.</summary>
/// <param name="Secret">The content.</param>
public sealed record GadgetScrapped(string Secret);

/// <summary>Cannot be built.</summary>
public sealed class UnbuildableHandler : IModuleEventHandler<GadgetScrapped>
{
    public UnbuildableHandler() => throw new InvalidOperationException("this handler cannot be built");

    public Task HandleAsync(GadgetScrapped moduleEvent, CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>A scoped service that fails when its scope ends.</summary>
public sealed class FailsOnDispose : IDisposable
{
    public void Dispose() => throw new InvalidOperationException("this service cannot be disposed");
}

/// <summary>Handles the event, and then its scope fails to end.</summary>
/// <param name="dependency">The service that fails.</param>
public sealed class UndisposableHandler(FailsOnDispose dependency) : IModuleEventHandler<GadgetScrapped>
{
    public Task HandleAsync(GadgetScrapped moduleEvent, CancellationToken cancellationToken)
    {
        _ = dependency;
        return Task.CompletedTask;
    }
}

/// <summary>The healthy handler, as another module would have.</summary>
/// <param name="probe">Records the delivery.</param>
/// <param name="mark">Identifies the scope.</param>
public sealed class HealthyHandler(ReactionProbe probe, ScopeMark mark) : IModuleEventHandler<GadgetScrapped>
{
    public Task HandleAsync(GadgetScrapped moduleEvent, CancellationToken cancellationToken)
    {
        probe.Record("healthy", moduleEvent.Secret, mark.Id);
        return Task.CompletedTask;
    }
}

/// <summary>
/// The event bus on its own: publishing hands the event over and returns, and one hosted reader
/// runs every registered handler outside the publisher's work. The handlers are registered by the
/// assembly scan, so these tests also prove a module writes no registration line.
/// </summary>
public sealed class InMemoryEventBusTests
{
    [Test]
    public async Task A_published_event_reaches_every_handler_each_in_a_scope_of_its_own()
    {
        await using var rig = await Rig.StartAsync();

        await rig.Bus.PublishAsync(new GadgetRetired("one"));
        var first = await rig.Probe.NextAsync();
        var second = await rig.Probe.NextAsync();

        await Assert.That(new[] { first.Handler, second.Handler }).IsEquivalentTo(["first", "second"]);
        await Assert.That(first.Secret).IsEqualTo("one");
        await Assert.That(second.Scope).IsNotEqualTo(first.Scope);

        await rig.Bus.PublishAsync(new GadgetRetired("two"));
        await Assert.That((await rig.Probe.NextAsync()).Scope).IsNotEqualTo(first.Scope);
    }

    [Test]
    public async Task An_event_published_as_its_base_type_reaches_the_handlers_of_its_own_type()
    {
        await using var rig = await Rig.StartAsync();

        await rig.Bus.PublishAsync<object>(new GadgetRetired("typed"));

        await Assert.That((await rig.Probe.NextAsync()).Secret).IsEqualTo("typed");
    }

    [Test]
    public async Task Publishing_returns_while_a_handler_is_still_blocked()
    {
        await using var rig = await Rig.StartAsync();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        rig.Probe.OnFirst = _ =>
        {
            entered.TrySetResult();
            return release.Task;
        };

        await rig.Bus.PublishAsync(new GadgetRetired("slow"));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await rig.Bus.PublishAsync(new GadgetRetired("behind")).WaitAsync(TimeSpan.FromSeconds(5));

        // Both publishes returned and nothing has been handled: the publisher did not wait.
        await Assert.That(rig.Probe.TryNext(out _)).IsFalse();

        release.SetResult();
        await Assert.That((await rig.Probe.NextAsync()).Secret).IsEqualTo("slow");
    }

    [Test]
    public async Task A_failing_handler_stops_neither_the_next_handler_nor_the_next_event_and_is_not_retried()
    {
        await using var rig = await Rig.StartAsync();
        rig.Probe.OnFirst = secret => secret == "bad"
            ? throw new InvalidOperationException($"cannot handle {secret}-content")
            : Task.CompletedTask;

        await rig.Bus.PublishAsync(new GadgetRetired("bad"));
        await rig.Bus.PublishAsync(new GadgetRetired("good"));

        var seen = new[] { await rig.Probe.NextAsync(), await rig.Probe.NextAsync(), await rig.Probe.NextAsync() };
        await Assert.That(seen.Select(s => $"{s.Handler} {s.Secret}"))
            .IsEquivalentTo(["second bad", "first good", "second good"]);

        var error = rig.Logs.Entries.Single(entry => entry.Level == LogLevel.Error);
        await Assert.That(error.State["EventType"]).IsEqualTo(nameof(GadgetRetired));
        await Assert.That(error.State["HandlerType"]).IsEqualTo(nameof(FirstGadgetHandler));
        await Assert.That(error.State.Values.Any(value => value?.ToString()?.Contains("bad", StringComparison.Ordinal) == true))
            .IsFalse();
    }

    /// <summary>
    /// ADR-0002: one module's failing handler does not stop another module's handler. That holds for
    /// a handler that cannot be built and for a scope that cannot end, not only for a failed reaction.
    /// </summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_handler_that_fails_outside_its_reaction_stops_neither_the_others_nor_the_reader()
    {
        await using var rig = await Rig.StartAsync();

        await rig.Bus.PublishAsync(new GadgetScrapped("one"));
        await rig.Bus.PublishAsync(new GadgetScrapped("two"));
        var seen = new[] { await rig.Probe.NextAsync(), await rig.Probe.NextAsync() };
        await rig.StopAsync();

        await Assert.That(seen.Select(s => s.Secret)).IsEquivalentTo(["one", "two"]);
        await Assert.That(rig.Logs.Entries.Select(entry => entry.State["HandlerType"]).Distinct())
            .IsEquivalentTo(new object?[] { nameof(UnbuildableHandler), nameof(UndisposableHandler) });
    }

    [Test]
    public async Task An_event_without_a_handler_is_dropped_and_logs_no_error()
    {
        await using var rig = await Rig.StartAsync();

        await rig.Bus.PublishAsync(new GadgetIgnored());
        await rig.Bus.PublishAsync(new GadgetRetired("after"));

        await Assert.That((await rig.Probe.NextAsync()).Secret).IsEqualTo("after");
        await Assert.That(rig.Logs.Entries).IsEmpty();
    }

    [Test]
    public async Task An_event_still_waiting_when_the_bus_stops_is_lost()
    {
        await using var rig = await Rig.StartAsync();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        rig.Probe.OnFirst = _ =>
        {
            entered.TrySetResult();
            return release.Task;
        };

        await rig.Bus.PublishAsync(new GadgetRetired("in flight"));
        await rig.Bus.PublishAsync(new GadgetRetired("waiting"));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // The stop is requested before the first handler is let go, so the second event cannot start.
        var stopped = rig.StopAsync();
        release.SetResult();
        await stopped;

        var seen = new List<string>();
        while (rig.Probe.TryNext(out var next))
        {
            seen.Add(next.Secret);
        }

        await Assert.That(seen).Contains("in flight");
        await Assert.That(seen).DoesNotContain("waiting");
    }

    /// <summary>The bus and its reader, started and stopped the way a host does it.</summary>
    private sealed class Rig : IAsyncDisposable
    {
        private readonly ServiceProvider _provider;

        private Rig(ServiceProvider provider, ReactionProbe probe, RecordingLogger<ModuleEventReader> logs)
        {
            _provider = provider;
            Probe = probe;
            Logs = logs;
        }

        public ReactionProbe Probe { get; }

        public RecordingLogger<ModuleEventReader> Logs { get; }

        public IEventBus Bus => _provider.GetRequiredService<IEventBus>();

        public static async Task<Rig> StartAsync()
        {
            var probe = new ReactionProbe();
            var logs = new RecordingLogger<ModuleEventReader>();
            var provider = new ServiceCollection()
                .AddLogging()
                .AddSingleton<ILogger<ModuleEventReader>>(logs)
                .AddSingleton(probe)
                .AddScoped<ScopeMark>()
                .AddScoped<FailsOnDispose>()
                .AddSharedApplication(typeof(InMemoryEventBusTests).Assembly)
                .AddInMemoryEventBus()
                .BuildServiceProvider();

            foreach (var hosted in provider.GetServices<IHostedService>())
            {
                await hosted.StartAsync(CancellationToken.None);
            }

            return new Rig(provider, probe, logs);
        }

        public async Task StopAsync()
        {
            foreach (var hosted in _provider.GetServices<IHostedService>())
            {
                await hosted.StopAsync(CancellationToken.None);
            }
        }

        public async ValueTask DisposeAsync()
        {
            await StopAsync();
            await _provider.DisposeAsync();
        }
    }
}
