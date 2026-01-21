using FluentValidation;
using Healthy.Appointment.Domain.Common;
using MediatR;

namespace Healthy.Appointment.Application.Common;

/// <summary>
/// MediatR pipeline behavior for validating requests using FluentValidation.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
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
            // Combine all validation errors into a single error message
            var errorMessages = failures
                .Select(f => f.ErrorMessage)
                .ToList();

            var combinedMessage = string.Join("; ", errorMessages);
            var validationError = Error.Validation(combinedMessage);

            // Return appropriate Result based on TResponse type
            return GetFailureResult(validationError);
        }

        return await next(cancellationToken);
    }

    private static TResponse GetFailureResult(Error error)
    {
        // If TResponse is Result (non-generic)
        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)(object)Result.Failure(error);
        }

        // If TResponse is Result<TValue> (generic)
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

        // If TResponse is not a Result type, throw (shouldn't happen in our architecture)
        throw new InvalidOperationException($"ValidationBehavior can only handle Result or Result<T> response types, but got {typeof(TResponse).Name}");
    }
}
