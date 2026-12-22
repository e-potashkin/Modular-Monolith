using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Domain.Abstractions;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Tests.Behaviors;
using NSubstitute;

namespace ModularMonolith.SharedKernel.Tests.Persistence;

/// <summary>A fact raised by <see cref="GadgetAggregate"/>.</summary>
public sealed record GadgetStamped : IDomainEvent
{
    public Guid Id { get; } = Guid.CreateVersion7();

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>A second fact, raised by a handler in the one-pass test.</summary>
public sealed record GadgetPolished : IDomainEvent
{
    public Guid Id { get; } = Guid.CreateVersion7();

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>A test-local aggregate that raises events on demand.</summary>
public sealed class GadgetAggregate : AggregateRoot
{
    private GadgetAggregate()
    {
    }

    public static GadgetAggregate Create() => new();

    public void Stamp() => Raise(new GadgetStamped());

    public void Polish() => Raise(new GadgetPolished());
}

/// <summary>
/// A context that never connects: the interceptor is driven by hand, so no save reaches Npgsql.
/// <see cref="OpenTransaction"/> lets a test claim an enclosing transaction is open, through a
/// replaced transaction manager, without a connection.
/// </summary>
public sealed class GadgetContext()
    : DbContext(new DbContextOptionsBuilder<GadgetContext>()
        .UseNpgsql("Host=unused;Database=unused")
        .ReplaceService<IDbContextTransactionManager, FakeTransactionManager>()
        .Options)
{
    public IDbContextTransaction? OpenTransaction { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<GadgetAggregate>(b =>
        {
            b.HasKey(g => g.Id);
            b.Ignore(g => g.DomainEvents);
        });
}

/// <summary>Reports whatever transaction the test context says is open.</summary>
/// <param name="current">The context being asked.</param>
public sealed class FakeTransactionManager(ICurrentDbContext current) : IDbContextTransactionManager
{
    public IDbContextTransaction? CurrentTransaction => ((GadgetContext)current.Context).OpenTransaction;

    public IDbContextTransaction BeginTransaction() => throw new NotSupportedException();

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public void CommitTransaction() => throw new NotSupportedException();

    public Task CommitTransactionAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public void RollbackTransaction() => throw new NotSupportedException();

    public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public void ResetState()
    {
    }

    public Task ResetStateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

/// <summary>Records that it ran, and optionally fails or raises a follow-up event.</summary>
public sealed class RecordingStampHandler(string name, List<string> log, Action<GadgetStamped>? onHandle = null)
    : IDomainEventHandler<GadgetStamped>
{
    public Task Handle(DomainEventNotification<GadgetStamped> notification, CancellationToken cancellationToken)
    {
        log.Add(name);
        onHandle?.Invoke(notification.DomainEvent);
        return Task.CompletedTask;
    }
}

/// <summary>Counts the follow-up events it receives.</summary>
public sealed class RecordingPolishHandler(List<string> log) : IDomainEventHandler<GadgetPolished>
{
    public Task Handle(DomainEventNotification<GadgetPolished> notification, CancellationToken cancellationToken)
    {
        log.Add("polish");
        return Task.CompletedTask;
    }
}

/// <summary>Records whether the token it was given is cancelled. Null means that it never ran.</summary>
public sealed class TokenRecordingHandler : IDomainEventHandler<GadgetStamped>
{
    public bool? WasCancelled { get; private set; }

    public Task Handle(DomainEventNotification<GadgetStamped> notification, CancellationToken cancellationToken)
    {
        WasCancelled = cancellationToken.IsCancellationRequested;
        return Task.CompletedTask;
    }
}

/// <summary>
/// The interceptor collects raised events on saving and hands them to handlers on saved, which
/// EF Core raises after the commit. The interceptor is driven directly with hand-built event data:
/// a real save would need a database, and none of these rules is a database rule. What this level
/// cannot show is that EF Core really calls those two hooks on a real commit and on a real
/// rollback; an integration test over PostgreSQL has to carry that (the Orders suite has it).
/// </summary>
public sealed class DomainEventDispatchInterceptorTests
{
    [Test]
    public async Task A_handler_receives_the_event_after_a_committing_save()
    {
        var log = new List<string>();
        var rig = new Rig(log, services => services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
            new RecordingStampHandler("only", log)));
        var gadget = rig.Track(g => g.Stamp());

        await rig.SaveAsync();

        await Assert.That(log).IsEquivalentTo(["only"]);
        await Assert.That(gadget.DomainEvents).IsEmpty();
    }

    /// <summary>
    /// The change is stored by then, so a caller that hangs up must not take the event with it:
    /// nothing delivers it again.
    /// </summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_caller_that_is_gone_after_the_commit_does_not_cancel_the_handlers()
    {
        var handler = new TokenRecordingHandler();
        var rig = new Rig([], services =>
            services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(handler));
        rig.Track(g => g.Stamp());
        using var request = new CancellationTokenSource();

        await rig.SavingAsync();
        await request.CancelAsync();
        await rig.SavedAsync(request.Token);

        await Assert.That(handler.WasCancelled).IsFalse();
    }

    [Test]
    public async Task Nothing_is_published_while_the_save_is_still_in_flight()
    {
        var log = new List<string>();
        var rig = new Rig(log, services => services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
            new RecordingStampHandler("only", log)));
        rig.Track(g => g.Stamp());

        await rig.SavingAsync();

        await Assert.That(log).IsEmpty();
    }

    [Test]
    public async Task A_unit_of_work_that_did_not_commit_hands_the_event_to_nobody()
    {
        var log = new List<string>();
        var rig = new Rig(log, services => services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
            new RecordingStampHandler("only", log)));
        var gadget = rig.Track(g => g.Stamp());

        await rig.SavingAsync();
        await rig.FailedAsync();

        await Assert.That(log).IsEmpty();

        // The fact is still on the aggregate, so a later committing save delivers it.
        await Assert.That(gadget.DomainEvents.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_failed_save_is_not_published_by_the_next_save_that_commits_nothing_of_its_own()
    {
        var log = new List<string>();
        var rig = new Rig(log, services => services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
            new RecordingStampHandler("only", log)));
        rig.Track(g => g.Stamp());

        await rig.SavingAsync();
        await rig.FailedAsync();
        await rig.SavedAsync();

        await Assert.That(log).IsEmpty();
    }

    [Test]
    public async Task The_first_failing_handler_stops_the_handlers_behind_it_and_fails_the_save()
    {
        var log = new List<string>();
        var rig = new Rig(log, services =>
        {
            services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
                new RecordingStampHandler("first", log));
            services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
                new RecordingStampHandler("middle", log, _ => throw new InvalidOperationException("middle failed")));
            services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
                new RecordingStampHandler("last", log));
        });
        rig.Track(g => g.Stamp());

        var exception = await Assert.That(rig.SaveAsync).Throws<DomainEventDispatchException>();

        await Assert.That(log).IsEquivalentTo(["first", "middle"]);
        await Assert.That(exception!.EventType).IsEqualTo(typeof(GadgetStamped));
        await Assert.That(exception.HandlerType).IsEqualTo(typeof(RecordingStampHandler));
        await Assert.That(exception.InnerException!.Message).IsEqualTo("middle failed");
    }

    [Test]
    public async Task A_failing_handler_stops_the_events_waiting_behind_it()
    {
        var log = new List<string>();
        var rig = new Rig(log, services =>
        {
            services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
                new RecordingStampHandler("stamp", log, _ => throw new InvalidOperationException("boom")));
            services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetPolished>>>(
                new RecordingPolishHandler(log));
        });
        var gadget = rig.Track(g =>
        {
            g.Stamp();
            g.Polish();
        });

        await Assert.That(rig.SaveAsync).Throws<DomainEventDispatchException>();
        await Assert.That(log).IsEquivalentTo(["stamp"]);

        // Neither event is kept for a later save: nothing delivers them again.
        await Assert.That(gadget.DomainEvents).IsEmpty();
        await rig.SaveAsync();
        await Assert.That(log).IsEquivalentTo(["stamp"]);
    }

    [Test]
    public async Task An_event_raised_inside_a_handler_is_not_dispatched_in_the_same_pass()
    {
        var log = new List<string>();
        GadgetAggregate? gadget = null;
        var rig = new Rig(log, services =>
        {
            services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
                new RecordingStampHandler("stamp", log, _ => gadget!.Polish()));
            services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetPolished>>>(
                new RecordingPolishHandler(log));
        });
        gadget = rig.Track(g => g.Stamp());

        await rig.SaveAsync();

        await Assert.That(log).IsEquivalentTo(["stamp"]);

        // Left for the next save, not lost and not published.
        await Assert.That(gadget.DomainEvents.Count).IsEqualTo(1);
        await Assert.That(gadget.DomainEvents[0]).IsTypeOf<GadgetPolished>();
    }

    [Test]
    public async Task Events_are_cleared_before_publishing_so_a_failed_handler_leaves_them_gone()
    {
        var log = new List<string>();
        var rig = new Rig(log, services =>
            services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
                new RecordingStampHandler("fails", log, _ => throw new InvalidOperationException("boom"))));
        var gadget = rig.Track(g => g.Stamp());

        await Assert.That(rig.SaveAsync).Throws<DomainEventDispatchException>();
        await Assert.That(gadget.DomainEvents).IsEmpty();

        // The next save has nothing to deliver again.
        log.Clear();
        await rig.SaveAsync();
        await Assert.That(log).IsEmpty();
    }

    [Test]
    public async Task A_handler_already_sees_the_aggregate_cleared()
    {
        var log = new List<string>();
        GadgetAggregate? gadget = null;
        var seenWhileHandling = -1;
        var rig = new Rig(log, services =>
            services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
                new RecordingStampHandler("probe", log, _ => seenWhileHandling = gadget!.DomainEvents.Count)));
        gadget = rig.Track(g => g.Stamp());

        await rig.SaveAsync();

        await Assert.That(seenWhileHandling).IsEqualTo(0);
    }

    [Test]
    public async Task A_save_inside_an_open_transaction_does_not_reach_handlers_before_that_transaction_commits()
    {
        var log = new List<string>();
        var rig = new Rig(log, services => services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
            new RecordingStampHandler("only", log)));
        var gadget = rig.Track(g => g.Stamp());
        rig.Context.OpenTransaction = Substitute.For<IDbContextTransaction>();

        await rig.SaveAsync();

        await Assert.That(log).IsEmpty();

        // Deferred, not dropped and not cleared: the event is still there to be delivered.
        await Assert.That(gadget.DomainEvents.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_deferred_event_is_delivered_by_the_first_save_made_outside_a_transaction()
    {
        var log = new List<string>();
        var rig = new Rig(log, services => services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
            new RecordingStampHandler("only", log)));
        var gadget = rig.Track(g => g.Stamp());
        rig.Context.OpenTransaction = Substitute.For<IDbContextTransaction>();
        await rig.SaveAsync();

        rig.Context.OpenTransaction = null;
        await rig.SaveAsync();

        await Assert.That(log).IsEquivalentTo(["only"]);
        await Assert.That(gadget.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task An_aggregate_with_no_column_change_still_has_its_events_dispatched()
    {
        var log = new List<string>();
        var rig = new Rig(log, services => services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
            new RecordingStampHandler("only", log)));
        var gadget = rig.Track(g => { });
        await Assert.That(rig.Context.Entry(gadget).State).IsEqualTo(EntityState.Unchanged);

        gadget.Stamp();
        await rig.SaveAsync();

        await Assert.That(log).IsEquivalentTo(["only"]);
    }

    [Test]
    public async Task A_handler_that_cannot_be_resolved_fails_the_save_and_is_named_by_its_interface()
    {
        var log = new List<string>();
        var rig = new Rig(log, services => services.AddScoped<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
            _ => throw new InvalidOperationException("this handler cannot be built")));
        rig.Track(g => g.Stamp());

        var exception = await Assert.That(rig.SaveAsync).Throws<DomainEventDispatchException>();

        // Resolution fails before any handler instance exists, so there is no concrete type to name.
        await Assert.That(exception!.HandlerType)
            .IsEqualTo(typeof(INotificationHandler<DomainEventNotification<GadgetStamped>>));
    }

    [Test]
    public async Task A_failure_is_logged_by_its_two_type_names_and_nothing_of_the_event()
    {
        var log = new List<string>();
        Guid eventId = default;
        var rig = new Rig(log, services =>
            services.AddSingleton<INotificationHandler<DomainEventNotification<GadgetStamped>>>(
                new RecordingStampHandler("fails", log, stamped =>
                {
                    eventId = stamped.Id;
                    throw new InvalidOperationException($"cannot handle {stamped.Id}");
                })));
        rig.Track(g => g.Stamp());

        var exception = await Assert.That(rig.SaveAsync).Throws<DomainEventDispatchException>();

        var entry = rig.Logs.Entries.Single();
        await Assert.That(entry.Level).IsEqualTo(LogLevel.Error);
        await Assert.That(entry.State["EventType"]).IsEqualTo(nameof(GadgetStamped));
        await Assert.That(entry.State["HandlerType"]).IsEqualTo(nameof(RecordingStampHandler));
        await Assert.That(entry.State.Values.Any(value => value?.ToString()?.Contains(eventId.ToString(), StringComparison.Ordinal) == true))
            .IsFalse();
        await Assert.That(exception!.Message).DoesNotContain(eventId.ToString());
    }

    /// <summary>One scope: a context, a log, a handler container and the interceptor under test.</summary>
    private sealed class Rig
    {
        private readonly DomainEventDispatchInterceptor _interceptor;

        public Rig(List<string> log, Action<IServiceCollection> register)
        {
            _ = log;
            var services = new ServiceCollection();
            register(services);
            _interceptor = new DomainEventDispatchInterceptor(services.BuildServiceProvider(), Logs);
        }

        public GadgetContext Context { get; } = new();

        public RecordingLogger<DomainEventDispatchInterceptor> Logs { get; } = new();

        public GadgetAggregate Track(Action<GadgetAggregate> raise)
        {
            var gadget = GadgetAggregate.Create();
            Context.Attach(gadget);
            raise(gadget);
            return gadget;
        }

        public async Task SavingAsync() =>
            await _interceptor.SavingChangesAsync(
                new DbContextEventData(null!, (_, _) => string.Empty, Context),
                default,
                CancellationToken.None);

        public async Task SavedAsync(CancellationToken cancellationToken = default) =>
            await _interceptor.SavedChangesAsync(
                new SaveChangesCompletedEventData(null!, (_, _) => string.Empty, Context, 1),
                1,
                cancellationToken);

        public async Task FailedAsync() =>
            await _interceptor.SaveChangesFailedAsync(
                new DbContextErrorEventData(null!, (_, _) => string.Empty, Context, new InvalidOperationException("save failed")),
                CancellationToken.None);

        /// <summary>A committing save: the two hooks EF Core raises around it, in order.</summary>
        public async Task SaveAsync()
        {
            await SavingAsync();
            await SavedAsync();
        }
    }
}
