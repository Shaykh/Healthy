using Asp.Versioning;
using Healthy.Payment.Application.Commands.ViewPlatformPayment;
using Healthy.Payment.Application.DTOs;
using Healthy.Payment.Application.Queries.ListPlatformPayments;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Payment.Api.Controllers;

/// <summary>Supervision des paiements par la plateforme : lecture seule, chaque consultation d'un détail est journalisée.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/payments")]
[Authorize(Policy = Policies.AdministerPlatform)]
public sealed class AdminPaymentsController : ControllerBase
{
    /// <summary>Liste les paiements (<c>listPlatformPayments</c>).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedPlatformPaymentsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromServices] IQueryHandler<ListPlatformPaymentsQuery, Result<PagedPlatformPaymentsResponse>> handler,
        [FromQuery] string? status,
        [FromQuery] string? olderThanMinutes,
        [FromQuery] string? alert,
        [FromQuery] string? establishmentId,
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(
            new ListPlatformPaymentsQuery(status, olderThanMinutes, alert, establishmentId, from, to, page, pageSize), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Détail d'un paiement (<c>getPlatformPayment</c>).</summary>
    [HttpGet("{paymentId:guid}")]
    [ProducesResponseType(typeof(PlatformPaymentDetailResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromServices] ICommandHandler<ViewPlatformPaymentCommand, Result<PlatformPaymentDetailResponse>> handler,
        Guid paymentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ViewPlatformPaymentCommand(paymentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
