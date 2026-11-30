using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;

namespace ModularMonolith.SharedKernel.Tests.Persistence;

/// <summary>
/// The answer is the change across one save, not the accumulator's total. The accumulator is
/// scoped, so a failure another save in the same scope recorded must not make this command look
/// like the one whose handler failed — that is the whole reason this extension exists.
/// </summary>
public sealed class SaveReportingFollowUpFailureTests
{
    [Test]
    public async Task A_save_whose_handlers_all_succeeded_reports_no_failure(CancellationToken cancellationToken)
    {
        var result = new GrowingResult();
        var unitOfWork = new SavingUnitOfWork(result, failuresToAdd: 0);

        var failed = await unitOfWork.SaveReportingFollowUpFailureAsync(result, cancellationToken);

        await Assert.That(failed).IsFalse();
        await Assert.That(unitOfWork.Saves).IsEqualTo(1);
    }

    [Test]
    public async Task A_save_whose_handler_failed_reports_the_failure(CancellationToken cancellationToken)
    {
        var result = new GrowingResult();
        var unitOfWork = new SavingUnitOfWork(result, failuresToAdd: 1);

        var failed = await unitOfWork.SaveReportingFollowUpFailureAsync(result, cancellationToken);

        await Assert.That(failed).IsTrue();
    }

    [Test]
    public async Task A_failure_another_save_left_on_the_scope_is_not_reported_as_this_one_s(CancellationToken cancellationToken)
    {
        var result = new GrowingResult();
        result.Add();

        var unitOfWork = new SavingUnitOfWork(result, failuresToAdd: 0);

        var failed = await unitOfWork.SaveReportingFollowUpFailureAsync(result, cancellationToken);

        await Assert.That(failed).IsFalse()
            .Because("the absolute count is already one, so only the delta can answer this.");
    }

    [Test]
    public async Task A_save_that_throws_lets_the_exception_out(CancellationToken cancellationToken)
    {
        var result = new GrowingResult();
        var unitOfWork = new ThrowingUnitOfWork();

        await Assert.That(async () => await unitOfWork.SaveReportingFollowUpFailureAsync(
                result,
                cancellationToken))
            .Throws<InvalidOperationException>();
    }

    /// <summary>An accumulator a test grows by hand, standing in for the dispatcher's own.</summary>
    private sealed class GrowingResult : IDomainEventDispatchResult
    {
        private readonly List<DomainEventHandlerFailure> _failures = [];

        public int Succeeded { get; private set; }

        public IReadOnlyList<DomainEventHandlerFailure> Failures => _failures;

        public void Add() =>
            _failures.Add(new DomainEventHandlerFailure(typeof(GrowingResult), new InvalidOperationException("boom")));
    }

    /// <summary>A unit of work whose save adds the failures a dispatched handler would have.</summary>
    private sealed class SavingUnitOfWork(GrowingResult result, int failuresToAdd) : IUnitOfWork
    {
        public int Saves { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saves++;
            for (var i = 0; i < failuresToAdd; i++)
            {
                result.Add();
            }

            return Task.FromResult(1);
        }
    }

    private sealed class ThrowingUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("the save failed");
    }
}
