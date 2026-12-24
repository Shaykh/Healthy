using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetBookingConditions;

/// <summary>Conditions de réservation d'un acte (<c>getBookingConditions</c>, route publique) ; paramètres nullables pour que leur absence donne <c>appointment.invalid_slot_query</c>.</summary>
public sealed record GetBookingConditionsQuery(Guid? ProfessionalId, Guid? SiteId, Guid? ActId) : IQuery<Result<BookingConditionsResponse>>;
