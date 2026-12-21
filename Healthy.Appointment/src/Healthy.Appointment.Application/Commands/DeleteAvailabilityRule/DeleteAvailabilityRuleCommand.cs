using Healthy.Shared.Application.Cqrs;

namespace Healthy.Appointment.Application.Commands.DeleteAvailabilityRule;

/// <summary>Suppression d'une plage (<c>deleteAvailabilityRule</c>) : les créneaux qu'elle produisait disparaissent des créneaux libres.</summary>
public sealed record DeleteAvailabilityRuleCommand(Guid RuleId) : ICommand;
