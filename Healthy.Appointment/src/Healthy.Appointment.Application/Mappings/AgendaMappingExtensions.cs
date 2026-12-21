using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Domain.Agenda;

namespace Healthy.Appointment.Application.Mappings;

/// <summary>Conversions des objets de l'agenda vers leurs réponses.</summary>
public static class AgendaMappingExtensions
{
    /// <summary>Convertit une plage en réponse.</summary>
    public static AvailabilityRuleResponse ToResponse(this AvailabilityRule rule) => new(
        rule.Id, rule.EstablishmentId, rule.ProfessionalId, rule.SiteId, rule.Weekday,
        AgendaFormats.FormatTime(rule.StartTime), AgendaFormats.FormatTime(rule.EndTime), rule.ActIds, rule.OnlineBooking, rule.ValidFrom, rule.ValidTo);

    /// <summary>Convertit un blocage en réponse.</summary>
    public static BlockResponse ToBlockResponse(this OccupiedSlot slot) =>
        new(slot.Id, slot.EstablishmentId, slot.ProfessionalId, DateTime.SpecifyKind(slot.Start, DateTimeKind.Utc), DateTime.SpecifyKind(slot.End, DateTimeKind.Utc), slot.Reason);

    /// <summary>Convertit un créneau libre en réponse (état <c>free</c>).</summary>
    public static SlotResponse ToResponse(this FreeSlot slot) => new(slot.Id, slot.ProfessionalId, slot.SiteId, slot.ActId, slot.Start, slot.End, "free");
}
