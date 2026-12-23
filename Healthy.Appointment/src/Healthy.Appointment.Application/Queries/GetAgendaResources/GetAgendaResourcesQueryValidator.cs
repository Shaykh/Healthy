using FluentValidation;

namespace Healthy.Appointment.Application.Queries.GetAgendaResources;

/// <summary>Validateur de <see cref="GetAgendaResourcesQuery"/> (les droits sont jugés par le handler).</summary>
public sealed class GetAgendaResourcesQueryValidator : AbstractValidator<GetAgendaResourcesQuery>
{
}
