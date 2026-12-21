using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.UpdateAvailabilityRule;

/// <summary>Modification d'une plage (<c>updateAvailabilityRule</c>) ; le praticien d'une plage ne change pas.</summary>
public sealed record UpdateAvailabilityRuleCommand(
    Guid RuleId,
    Guid ProfessionalId,
    Guid SiteId,
    int Weekday,
    string? StartTime,
    string? EndTime,
    IReadOnlyList<Guid>? ActIds,
    bool OnlineBooking,
    DateOnly? ValidFrom,
    DateOnly? ValidTo) : ICommand<Result<AvailabilityRuleResponse>>;
