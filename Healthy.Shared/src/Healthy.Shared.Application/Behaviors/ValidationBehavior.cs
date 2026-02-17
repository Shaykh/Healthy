using FluentValidation;
using Healthy.Shared.Domain.Common;
using MediatR;

namespace Healthy.Shared.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior for validating requests using FluentValidation.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!validators.Any())
        {
            return await next(cancellationToken);
        }

        var context = new ValidationContext<TRequest>(request);

        var validationResults = await Task.WhenAll(
            validators.Select(v => v.ValidateAsync(context, cancellationToken)));

        var failures = validationResults
            .Where(r => r.Errors.Count != 0)
            .SelectMany(r => r.Errors)
            .ToList();

        if (failures.Count != 0)
        {
            var errorMessages = failures.Select(f => f.ErrorMessage).ToList();
            var combinedMessage = string.Join("; ", errorMessages);
            var validationError = Error.Validation(combinedMessage);
            return GetFailureResult(validationError);
        }

        return await next(cancellationToken);
    }

    private static TResponse GetFailureResult(Error error)
    {
        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)(object)Result.Failure(error);
        }

        if (typeof(TResponse).IsGenericType && typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>))
        {
            var valueType = typeof(TResponse).GetGenericArguments()[0];
            var failureMethod = typeof(Result)
                .GetMethods()
                .First(m => m.Name == nameof(Result.Failure) &&
                           m.IsGenericMethod &&
                           m.GetParameters().Length == 1 &&
                           m.GetParameters()[0].ParameterType == typeof(Error))
                .MakeGenericMethod(valueType);

            var failureResult = failureMethod.Invoke(null, [error]);
            return (TResponse)failureResult!;
        }

        throw new InvalidOperationException($"ValidationBehavior can only handle Result or Result<T> response types, but got {typeof(TResponse).Name}");
    }
}
