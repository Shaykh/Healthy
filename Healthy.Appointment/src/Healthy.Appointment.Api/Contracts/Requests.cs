namespace Healthy.Appointment.Api.Contracts;

/// <summary>Corps de <c>createAvailabilityRule</c> et <c>updateAvailabilityRule</c> (<c>AvailabilityRuleInput</c> du contrat) ; heures locales <c>HH:mm</c>, jour de 1 (lundi) à 7.</summary>
public sealed record AvailabilityRuleRequest(
    Guid? ProfessionalId,
    Guid? SiteId,
    int? Weekday,
    string? StartTime,
    string? EndTime,
    List<Guid>? ActIds,
    bool? OnlineBooking,
    DateOnly? ValidFrom,
    DateOnly? ValidTo);

/// <summary>Corps de <c>blockSlots</c> (<c>BlockInput</c> du contrat).</summary>
public sealed record BlockRequest(Guid? ProfessionalId, DateTime? From, DateTime? To, string? Reason);

/// <summary>Corps de <c>bookAppointment</c> (<c>BookingInput</c> du contrat) ; <c>slotId</c> est l'identifiant de contrôle du créneau (UUID v5). Le questionnaire n'est pas traité à l'itération 16.</summary>
public sealed record BookingRequest(
    Guid? ProfessionalId,
    Guid? SiteId,
    Guid? ActId,
    DateTime? Start,
    Guid? SlotId,
    Guid? PatientId,
    string? Type,
    string? PaymentMode,
    Guid? WaitlistOfferId);

/// <summary>Créneau choisi (<c>SlotSelection</c> du contrat).</summary>
public sealed record SlotSelectionRequest(Guid? ProfessionalId, Guid? SiteId, Guid? ActId, DateTime? Start, Guid? SlotId);

/// <summary>Corps de <c>rescheduleAppointment</c> (<c>RescheduleInput</c> du contrat).</summary>
public sealed record RescheduleRequest(SlotSelectionRequest? NewSlot);

/// <summary>Corps de <c>cancelAppointment</c> (<c>CancellationInput</c> du contrat) : motif libre de 500 caractères au plus (V11), jamais publié.</summary>
public sealed record CancellationRequest(string? Reason);

/// <summary>Corps de <c>joinWaitlist</c> (<c>WaitlistInput</c> du contrat).</summary>
public sealed record WaitlistRequest(Guid? ProfessionalId, Guid? PatientId, DateTime? WantedFrom, DateTime? WantedTo);
