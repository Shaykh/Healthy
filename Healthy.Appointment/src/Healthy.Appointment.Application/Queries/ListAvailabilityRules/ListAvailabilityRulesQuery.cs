using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.ListAvailabilityRules;

/// <summary>Plages de l'établissement actif (<c>listAvailabilityRules</c>), filtrables par praticien et par site.</summary>
public sealed record ListAvailabilityRulesQuery(Guid? ProfessionalId, Guid? SiteId) : IQuery<Result<IReadOnlyList<AvailabilityRuleResponse>>>;
