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
        return (TResponse)Result.FromError(typeof(TResponse), error);
    }
}
