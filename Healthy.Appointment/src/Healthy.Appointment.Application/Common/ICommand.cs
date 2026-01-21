using Healthy.Appointment.Domain.Common;
using MediatR;

namespace Healthy.Appointment.Application.Common;

/// <summary>
/// Marker interface for commands (write operations).
/// </summary>
public interface ICommand<out TResponse> : IRequest<TResponse>
{
}

/// <summary>
/// Marker interface for commands that don't return a value.
/// </summary>
public interface ICommand : IRequest<Result>
{
}
