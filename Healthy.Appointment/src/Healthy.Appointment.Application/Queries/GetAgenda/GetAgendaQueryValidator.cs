using FluentValidation;

namespace Healthy.Appointment.Application.Queries.GetAgenda;

/// <summary>Validateur de <see cref="GetAgendaQuery"/> (les contrôles sont faits par le handler : code stable <c>appointment.invalid_agenda_query</c>).</summary>
public sealed class GetAgendaQueryValidator : AbstractValidator<GetAgendaQuery>
{
}
