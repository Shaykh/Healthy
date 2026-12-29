using Asp.Versioning;
using Healthy.Payment.Application.Commands.ReceivePaymentNotification;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Payment.Api.Controllers;

/// <summary>Notifications de l'agrégateur (<c>receivePaymentNotification</c>) : anonymes, authentifiées par la signature du corps brut, limitées en taille.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/payments/webhooks")]
public sealed class PaymentWebhooksController : ControllerBase
{
    /// <summary>Taille maximale acceptée pour une notification.</summary>
    public const int MaxBodySize = 16 * 1024;

    /// <summary>Reçoit une notification ; <c>204</c>.</summary>
    [HttpPost("{provider}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Receive(
        [FromServices] ICommandHandler<ReceivePaymentNotificationCommand, Result> handler,
        string provider,
        [FromHeader(Name = "X-Payment-Signature")] string? signature,
        [FromHeader(Name = "X-Payment-Timestamp")] string? timestamp,
        CancellationToken cancellationToken)
    {
        if (Request.ContentLength > MaxBodySize)
            return StatusCode(StatusCodes.Status413PayloadTooLarge);

        // Lecture bornée : un corps sans longueur annoncée ne doit pas être accumulé sans limite.
        var buffer = new byte[MaxBodySize + 1];
        var length = await Request.Body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
        if (length > MaxBodySize)
            return StatusCode(StatusCodes.Status413PayloadTooLarge);

        var result = await handler.HandleAsync(new ReceivePaymentNotificationCommand(provider, signature, timestamp, buffer[..length]), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : NoContent();
    }
}
