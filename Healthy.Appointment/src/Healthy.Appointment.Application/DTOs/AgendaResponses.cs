namespace Healthy.Appointment.Application.DTOs;

/// <summary>Plage de disponibilité (schéma <c>AvailabilityRule</c> du contrat) ; heures locales <c>HH:mm</c> d'<c>Africa/Abidjan</c>.</summary>
public sealed record AvailabilityRuleResponse(
    Guid Id,
    Guid EstablishmentId,
    Guid ProfessionalId,
    Guid SiteId,
    int Weekday,
    string StartTime,
    string EndTime,
    IReadOnlyList<Guid> ActIds,
    bool OnlineBooking,
    DateOnly? ValidFrom,
    DateOnly? ValidTo);

/// <summary>Blocage d'un praticien (schéma <c>Block</c> du contrat) ; le motif n'est jamais affiché au patient.</summary>
public sealed record BlockResponse(Guid Id, Guid EstablishmentId, Guid ProfessionalId, DateTime From, DateTime To, string? Reason);

/// <summary>Créneau libre calculé (schéma <c>Slot</c> du contrat) ; seul l'état <c>free</c> est servi par la route publique.</summary>
public sealed record SlotResponse(Guid Id, Guid ProfessionalId, Guid SiteId, Guid ActId, DateTime Start, DateTime End, string State);
