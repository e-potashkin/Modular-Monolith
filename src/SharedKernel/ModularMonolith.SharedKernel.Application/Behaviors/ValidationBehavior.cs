using ErrorOr;
using FluentValidation;
using MediatR;

namespace ModularMonolith.SharedKernel.Application.Behaviors;

/// <summary>
/// Runs every registered validator for a request before its handler. A request that fails
/// validation never reaches the handler; its failures come back as validation errors, which the
/// API layer renders as a validation problem response.
/// </summary>
/// <typeparam name="TRequest">The request validated.</typeparam>
/// <typeparam name="TResponse">The response type, which must be an <see cref="IErrorOr"/>.</typeparam>
/// <param name="validators">Every validator registered for the request.</param>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : IErrorOr
{
    /// <inheritdoc />
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var applicable = validators.ToList();
        if (applicable.Count == 0)
        {
            return await next(cancellationToken).ConfigureAwait(false);
        }

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(
                applicable.Select(v => v.ValidateAsync(context, cancellationToken)))
            .ConfigureAwait(false);

        var errors = results
            .SelectMany(result => result.Errors)
            .Where(failure => failure is not null)
            .Select(failure => Error.Validation(failure.PropertyName, failure.ErrorMessage))
            .ToList();

        return errors.Count == 0
            ? await next(cancellationToken).ConfigureAwait(false)
            : (TResponse)(dynamic)errors;
    }
}
