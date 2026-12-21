using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.CreateAvailabilityRule;

/// <summary>Création d'une plage de disponibilité (<c>createAvailabilityRule</c>, US-039) ; heures locales <c>HH:mm</c>, jour ISO de 1 à 7.</summary>
public sealed record CreateAvailabilityRuleCommand(
    Guid ProfessionalId,
    Guid SiteId,
    int Weekday,
    string? StartTime,
    string? EndTime,
    IReadOnlyList<Guid>? ActIds,
    bool OnlineBooking,
    DateOnly? ValidFrom,
    DateOnly? ValidTo) : ICommand<Result<AvailabilityRuleResponse>>;
