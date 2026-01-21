using MediatR;

namespace Healthy.Appointment.Application.Common;

/// <summary>
/// Marker interface for queries (read operations).
/// </summary>
public interface IQuery<out TResponse> : IRequest<TResponse>
{
}
