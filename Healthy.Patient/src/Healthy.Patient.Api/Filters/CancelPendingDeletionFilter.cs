using Healthy.Patient.Application.Commands.CancelPendingAccountDeletion;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Healthy.Patient.Api.Filters;

/// <summary>
/// Annule la demande de suppression de compte à la <b>première requête</b> d'un patient reconnecté vers ses routes <c>/patients/me</c> (RG-007, D10). Les sessions ayant été révoquées à la
/// demande, une requête authentifiée portant un jeton émis après celle-ci est une reconnexion par OTP. Le filtre s'exécute avant l'action : la réponse de cette première requête
/// montre déjà le compte <c>active</c> ; l'événement <c>patient.deletion-cancelled</c> est publié. Un échec de l'annulation ne bloque pas la requête (elle sera retentée à la suivante).
/// </summary>
public sealed class CancelPendingDeletionFilter(
    ICommandHandler<CancelPendingAccountDeletionCommand, Result<bool>> handler,
    ILogger<CancelPendingDeletionFilter> logger) : IAsyncActionFilter
{
    /// <inheritdoc />
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated == true)
        {
            try
            {
                var issuedAt = long.TryParse(context.HttpContext.User.FindFirst("iat")?.Value, out var seconds)
                    ? DateTimeOffset.FromUnixTimeSeconds(seconds)
                    : (DateTimeOffset?)null;
                await handler.HandleAsync(new CancelPendingAccountDeletionCommand(issuedAt), context.HttpContext.RequestAborted);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "The pending account deletion could not be cancelled on this request.");
            }
        }

        await next();
    }
}
