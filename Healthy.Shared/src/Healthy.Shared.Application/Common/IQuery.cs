using MediatR;

namespace Healthy.Shared.Application.Common;

/// <summary>
/// Marker interface for queries (read operations).
/// </summary>
public interface IQuery<out TResponse> : IRequest<TResponse>
{
}
