using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.ListMyAppointments;

/// <summary>Liste les rendez-vous du patient connecté et de ses personnes à charge (D7), ou ceux d'un seul d'entre eux (<c>404</c> hors portée). Lecture à travers les établissements, bornée par la RLS patient.</summary>
public sealed class ListMyAppointmentsQueryHandler(
    ICurrentUser user,
    IAccessGuard guard,
    IGuardianshipDirectory guardianships,
    IAppointmentRepository appointments,
    TimeProvider clock) : IQueryHandler<ListMyAppointmentsQuery, Result<PagedAppointmentsResponse>>
{
    public async Task<Result<PagedAppointmentsResponse>> HandleAsync(ListMyAppointmentsQuery query, CancellationToken cancellationToken)
    {
        if (user.PatientId is not { } caller)
            return Result.Failure<PagedAppointmentsResponse>(BookingErrors.BookingNotAllowed());

        if (query.Scope is not (null or "upcoming" or "past"))
            return Result.Failure<PagedAppointmentsResponse>(BookingErrors.InvalidQuery("The scope must be 'upcoming' or 'past'."));

        IReadOnlyCollection<Guid> patients;
        if (query.PatientId is { } requested)
        {
            if ((await guard.IsSelfOrGuardianAsync(requested, cancellationToken)).IsFailure)
                return Result.Failure<PagedAppointmentsResponse>(BookingErrors.PatientNotFound());
            patients = [requested];
        }
        else
        {
            patients = [caller, .. await guardianships.ListDependentIdsAsync(caller, cancellationToken)];
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var (items, total) = await appointments.ListForPatientsAsync(patients, query.Scope != "past", now, query.Page, query.PageSize, cancellationToken);
        return Result.Success(new PagedAppointmentsResponse(items.Select(a => a.ToResponse(now)).ToList(), query.Page, query.PageSize, total));
    }
}
