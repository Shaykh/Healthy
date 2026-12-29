using Asp.Versioning;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.SupportListPatientAppointments;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Appointment.Api.Controllers;

/// <summary>Volet rendez-vous de l'assistance (<c>x-service: Appointment</c>, POL-193, D16) : lecture seule, journalisée.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/support/accounts")]
public sealed class SupportAccountsController : ControllerBase
{
    /// <summary>Rendez-vous d'un compte, sans acte ni motif (<c>supportListPatientAppointments</c>).</summary>
    [HttpGet("{patientId:guid}/appointments")]
    [Authorize(Policy = Policies.SupportAccounts)]
    [ProducesResponseType(typeof(PagedSupportAppointmentsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAppointments(
        [FromServices] IQueryHandler<SupportListPatientAppointmentsQuery, Result<PagedSupportAppointmentsResponse>> handler,
        Guid patientId,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await handler.HandleAsync(new SupportListPatientAppointmentsQuery(patientId, page, pageSize), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
