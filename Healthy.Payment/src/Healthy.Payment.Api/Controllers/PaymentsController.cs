using Asp.Versioning;
using Healthy.Payment.Api.Contracts;
using Healthy.Payment.Application.Commands.InitiatePayment;
using Healthy.Payment.Application.Commands.RefundPayment;
using Healthy.Payment.Application.DTOs;
using Healthy.Payment.Application.Queries.GetPayment;
using Healthy.Payment.Application.Queries.ListEstablishmentPayments;
using Healthy.Payment.Application.Queries.ListMyPayments;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Payment.Api.Controllers;

/// <summary>Paiements (<c>x-service: Payment</c>, itération 17) : initiation, lectures et remboursement. Les droits fins sont dans les gestionnaires (ABAC).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/payments")]
public sealed class PaymentsController : ControllerBase
{
    /// <summary>Initie le paiement d'un rendez-vous (<c>initiatePayment</c>) ; <c>201</c>.</summary>
    [HttpPost]
    [Idempotent]
    [Authorize(Policy = Policies.PayAppointment)]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Initiate(
        [FromServices] ICommandHandler<InitiatePaymentCommand, Result<PaymentResponse>> handler,
        [FromBody] PaymentInitiationRequest request,
        CancellationToken cancellationToken)
    {
        var command = new InitiatePaymentCommand(request.AppointmentId ?? Guid.Empty, request.Channel, request.PayerPhone);
        var result = await handler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/payments/{result.Value.Id}", result.Value);
    }

    /// <summary>Paiements de l'établissement actif (<c>listEstablishmentPayments</c>).</summary>
    [HttpGet]
    [Authorize(Policy = Policies.ManagePayments)]
    [ProducesResponseType(typeof(PagedPaymentsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListEstablishment(
        [FromServices] IQueryHandler<ListEstablishmentPaymentsQuery, Result<PagedPaymentsResponse>> handler,
        [FromQuery] string? status,
        [FromQuery] string? appointmentCode,
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(new ListEstablishmentPaymentsQuery(status, appointmentCode, from, to, page, pageSize), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Mes paiements et ceux de mes proches (<c>listMyPayments</c>).</summary>
    [HttpGet("mine")]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(PagedPaymentsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMine(
        [FromServices] IQueryHandler<ListMyPaymentsQuery, Result<PagedPaymentsResponse>> handler,
        [FromQuery] string? appointmentId,
        [FromQuery] string? patientId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(new ListMyPaymentsQuery(appointmentId, patientId, page, pageSize), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Consulte un paiement (<c>getPayment</c>).</summary>
    [HttpGet("{paymentId:guid}")]
    [Authorize(Policy = Policies.ReadPayment)]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromServices] IQueryHandler<GetPaymentQuery, Result<PaymentResponse>> handler,
        Guid paymentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetPaymentQuery(paymentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Demande un remboursement (<c>refundPayment</c>) ; <c>201</c>.</summary>
    [HttpPost("{paymentId:guid}/refunds")]
    [Idempotent]
    [Authorize(Policy = Policies.ManagePayments)]
    [ProducesResponseType(typeof(RefundResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Refund(
        [FromServices] ICommandHandler<RefundPaymentCommand, Result<RefundResponse>> handler,
        Guid paymentId,
        [FromBody] PaymentRefundRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new RefundPaymentCommand(paymentId, request.AmountXof, request.Reason), cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/payments/{paymentId}", result.Value);
    }
}
