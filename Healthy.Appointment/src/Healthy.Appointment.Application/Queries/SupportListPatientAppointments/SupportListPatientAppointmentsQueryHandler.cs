using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Appointment;

namespace Healthy.Appointment.Application.Queries.SupportListPatientAppointments;

/// <summary>
/// <c>404</c> quand ni compte ni rendez-vous n'est connu, sans distinguer les deux ; chaque consultation réussie est journalisée dans la même transaction
/// (<c>appointment.admin-action-recorded</c>, <c>support-view-appointments</c>).
/// </summary>
public sealed class SupportListPatientAppointmentsQueryHandler(
    ISupportAppointmentsReader reader,
    IBookingEligibilityRepository eligibility,
    ICurrentUser user,
    IOutboxWriter outbox,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IQueryHandler<SupportListPatientAppointmentsQuery, Result<PagedSupportAppointmentsResponse>>
{
    /// <summary>Clé de routage du journal d'audit d'Appointment.</summary>
    private const string AuditRoutingKey = "appointment.admin-action-recorded";

    public async Task<Result<PagedSupportAppointmentsResponse>> HandleAsync(SupportListPatientAppointmentsQuery query, CancellationToken cancellationToken)
    {
        var (items, total) = await reader.ListAsync(query.PatientId, query.Page, query.PageSize, cancellationToken);
        if (total == 0 && await eligibility.GetProfileAsync(query.PatientId, cancellationToken) is not { Erased: false })
            return Result.Failure<PagedSupportAppointmentsResponse>(BookingErrors.PatientNotFound());

        var now = clock.GetUtcNow().UtcDateTime;
        await outbox.EnqueueAsync(AuditRoutingKey, new AppointmentAdminActionRecordedIntegrationEvent
        {
            ActorId = user.Subject ?? string.Empty,
            ActorRoles = user.PlatformRoles.Order(StringComparer.Ordinal).ToList(),
            Action = "support-view-appointments",
            SubjectKind = "patient",
            SubjectId = query.PatientId.ToString(),
            OccurredAt = now,
            OccurredOn = now
        }, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new PagedSupportAppointmentsResponse(
            items.Select(a => new SupportAppointmentResponse(a.Code, a.Start, a.ProfessionalDisplayName, a.SiteName, a.Status)).ToList(), query.Page, query.PageSize, total));
    }
}
