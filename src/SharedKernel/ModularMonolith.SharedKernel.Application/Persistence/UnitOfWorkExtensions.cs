using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.SharedKernel.Application.Persistence;

/// <summary>Saving, and reading what the save's own domain event handlers did.</summary>
public static class UnitOfWorkExtensions
{
    extension(IUnitOfWork unitOfWork)
    {
        /// <summary>
        /// Commits, then answers whether a domain event handler failed during <em>this</em> save.
        /// </summary>
        /// <remarks>
        /// The accumulator is scoped, not per save: another context saving in the same scope adds
        /// to the same list, so the absolute count cannot tell this command's failure from someone
        /// else's. The answer is therefore the delta across the save. That two-step protocol was
        /// hand-written at every saving handler and in the generator's sample, and its halves have
        /// to stay in step or the handler reports the wrong thing. It is one call here instead.
        /// </remarks>
        /// <param name="dispatchResult">The scope's accumulator of handler outcomes.</param>
        /// <param name="cancellationToken">Observed while committing.</param>
        /// <returns><see langword="true"/> when a handler this save ran failed.</returns>
        public async Task<bool> SaveReportingFollowUpFailureAsync(
            IDomainEventDispatchResult dispatchResult,
            CancellationToken cancellationToken = default)
        {
            var failuresBefore = dispatchResult.Failures.Count;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return dispatchResult.Failures.Count > failuresBefore;
        }
    }
}
