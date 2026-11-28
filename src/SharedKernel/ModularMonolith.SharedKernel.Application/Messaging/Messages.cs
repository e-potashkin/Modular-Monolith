// SA1649 asks for one type per file named after it. These files deliberately group a few
// small, closely related contracts that are read together. The rule still applies
// everywhere else; remove this suppression if the group is ever split.
#pragma warning disable SA1649
using ErrorOr;
using MediatR;

namespace ModularMonolith.SharedKernel.Application.Messaging;

/// <summary>A request that changes state and returns nothing but success or an error.</summary>
public interface ICommand : IRequest<ErrorOr<Success>>;

/// <summary>A request that changes state and returns a value.</summary>
/// <typeparam name="TResponse">What the command returns on success.</typeparam>
public interface ICommand<TResponse> : IRequest<ErrorOr<TResponse>>;

/// <summary>Handles a command that returns nothing but success or an error.</summary>
/// <typeparam name="TCommand">The command handled.</typeparam>
public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand, ErrorOr<Success>>
    where TCommand : ICommand;

/// <summary>Handles a command that returns a value.</summary>
/// <typeparam name="TCommand">The command handled.</typeparam>
/// <typeparam name="TResponse">What the command returns on success.</typeparam>
public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, ErrorOr<TResponse>>
    where TCommand : ICommand<TResponse>;

/// <summary>A request that reads state without changing it.</summary>
/// <typeparam name="TResponse">What the query returns.</typeparam>
public interface IQuery<TResponse> : IRequest<ErrorOr<TResponse>>;

/// <summary>Handles a query.</summary>
/// <typeparam name="TQuery">The query handled.</typeparam>
/// <typeparam name="TResponse">What the query returns.</typeparam>
public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, ErrorOr<TResponse>>
    where TQuery : IQuery<TResponse>;
