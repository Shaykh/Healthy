using MediatR;

namespace Healthy.Shared.Application.Common;

/// <summary>
/// Interface for command handlers (write operations).
/// </summary>
/// <typeparam name="TCommand">The command type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
}

/// <summary>
/// Interface for command handlers that don't return a value.
/// </summary>
/// <typeparam name="TCommand">The command type.</typeparam>
public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand, Healthy.Shared.Domain.Common.Result>
    where TCommand : ICommand
{
}
