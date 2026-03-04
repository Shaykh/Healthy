using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Resilience;
using MediatR;

namespace Healthy.Shared.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior that applies application-level retry (Polly) to commands only.
/// Retries on transient failures (e.g. DB connection, timeout); does not retry on validation or business rule failures.
/// </summary>
public sealed class ApplicationRetryBehavior<TRequest, TResponse>(IApplicationRetryPipeline pipeline)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!IsCommand(typeof(TRequest)))
        {
            return await next(cancellationToken);
        }

        return await pipeline.ExecuteAsync(async ct =>
        {
            var response = await next(ct);
            return response;
        }, cancellationToken);
    }

    private static bool IsCommand(Type requestType)
    {
        if (typeof(ICommand).IsAssignableFrom(requestType))
            return true;
        return requestType.GetInterfaces()
            .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommand<>));
    }
}
