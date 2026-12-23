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

/// <summary>Occurrence datée d'une plage dans la période de l'agenda (schéma <c>AgendaAvailability</c> du contrat) ; instants en UTC.</summary>
public sealed record AgendaAvailabilityResponse(Guid RuleId, Guid ProfessionalId, Guid SiteId, DateTime Start, DateTime End, bool OnlineBooking);

/// <summary>Site actif de l'établissement (schéma <c>AgendaSite</c> du contrat).</summary>
public sealed record AgendaSiteResponse(Guid Id, string Name);

/// <summary>Praticien actif et non suspendu de l'établissement (schéma <c>AgendaPractitioner</c> du contrat) : identifiant et nom affiché seulement.</summary>
public sealed record AgendaPractitionerResponse(Guid ProfessionalId, string DisplayName);

/// <summary>Acte non supprimé d'un praticien (schéma <c>AgendaAct</c> du contrat) : ni tarif, ni autre donnée.</summary>
public sealed record AgendaActResponse(Guid Id, Guid ProfessionalId, string Label, int DurationMinutes, bool OnlineBooking);

/// <summary>Ressources de l'agenda de l'établissement actif (schéma <c>AgendaResources</c> du contrat), lues dans les projections d'Appointment.</summary>
public sealed record AgendaResourcesResponse(
    IReadOnlyList<AgendaSiteResponse> Sites,
    IReadOnlyList<AgendaPractitionerResponse> Practitioners,
    IReadOnlyList<AgendaActResponse> Acts);

/// <summary>
/// Agenda d'une période (schéma <c>Agenda</c> du contrat) : plages (y compris non réservables en ligne), blocages et rendez-vous (vides jusqu'à l'itération 16 : l'ancien modèle de
/// rendez-vous n'a pas d'établissement).
/// </summary>
public sealed record AgendaResponse(
    DateTime From,
    DateTime To,
    IReadOnlyList<AgendaAvailabilityResponse> Availability,
    IReadOnlyList<BlockResponse> Blocks,
    IReadOnlyList<AppointmentResponse> Appointments);
