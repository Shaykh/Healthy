using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointment;

/// <summary>Lit un rendez-vous : le patient ou son responsable (D7), ou un professionnel de l'établissement actif ; toute autre demande est <c>404</c> (RG, ressource hors portée). Seule lecture qui rend le motif d'annulation (REV-16-011).</summary>
public sealed class GetAppointmentQueryHandler(ICurrentUser user, IAccessGuard guard, IAppointmentRepository appointments, TimeProvider clock)
    : IQueryHandler<GetAppointmentQuery, Result<AppointmentResponse>>
{
    public async Task<Result<AppointmentResponse>> HandleAsync(GetAppointmentQuery query, CancellationToken cancellationToken)
    {
        var appointment = await appointments.GetAsync(query.AppointmentId, cancellationToken);
        if (appointment is null)
            return Result.Failure<AppointmentResponse>(BookingErrors.AppointmentNotFound(query.AppointmentId));

        var allowed = user.PatientId is not null
            ? await guard.IsSelfOrGuardianAsync(appointment.PatientId, cancellationToken)
            : guard.IsActiveEstablishment(appointment.EstablishmentId);
        return allowed.IsFailure ? Result.Failure<AppointmentResponse>(BookingErrors.AppointmentNotFound(query.AppointmentId)) : Result.Success(appointment.ToResponse(clock.GetUtcNow().UtcDateTime) with { CancellationReason = appointment.CancellationReason });
    }
}
