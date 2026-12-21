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
