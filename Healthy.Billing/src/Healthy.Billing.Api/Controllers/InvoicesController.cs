using Asp.Versioning;
using Healthy.Billing.Application.Commands.CreateInvoice;
using Healthy.Billing.Application.Commands.DeleteInvoice;
using Healthy.Billing.Application.Commands.UpdateInvoice;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Queries.GetInvoiceById;
using Healthy.Billing.Application.Queries.GetInvoices;
using Healthy.Billing.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Billing.Api.Controllers;

/// <summary>
/// Controller for managing invoices.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireBillingStaff)]
public sealed class InvoicesController : ControllerBase
{
    /// <summary>
    /// Gets an invoice by ID.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        [FromServices] IQueryHandler<GetInvoiceByIdQuery, Result<InvoiceResponse>> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var query = new GetInvoiceByIdQuery(id);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets a paginated list of invoices with optional patient and status filters.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<InvoiceResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetList(
        [FromServices] IQueryHandler<GetInvoicesQuery, Result<PagedResult<InvoiceResponse>>> handler,
        [FromQuery] Guid? patientId = null,
        [FromQuery] InvoiceStatus? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetInvoicesQuery(patientId, status, page, pageSize);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Creates a new invoice. Invoice number is auto-generated (e.g. INV-2025-00001).
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromServices] ICommandHandler<CreateInvoiceCommand, Result<InvoiceResponse>> handler,
        [FromBody] CreateInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateInvoiceCommand(
            request.PatientId,
            request.Status,
            request.Amount,
            request.Currency,
            request.IssueDate,
            request.DueDate,
            request.Description);

        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// Updates an existing invoice.
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        [FromServices] ICommandHandler<UpdateInvoiceCommand, Result<InvoiceResponse>> handler,
        Guid id,
        [FromBody] UpdateInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateInvoiceCommand(
            id,
            request.Status,
            request.Amount,
            request.Currency,
            request.DueDate,
            request.Description);

        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Deletes an invoice (soft delete).
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        [FromServices] ICommandHandler<DeleteInvoiceCommand, Result> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new DeleteInvoiceCommand(id);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return NoContent();
    }

}
