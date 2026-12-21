using FluentValidation;

namespace Healthy.Appointment.Application.Queries.ListAvailableSlots;

/// <summary>Validateur de <see cref="ListAvailableSlotsQuery"/> (les contrôles sont faits par le handler : code stable <c>appointment.invalid_slot_query</c>).</summary>
public sealed class ListAvailableSlotsQueryValidator : AbstractValidator<ListAvailableSlotsQuery>
{
}
