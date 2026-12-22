using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAgenda;

/// <summary>
/// Agenda d'un ou plusieurs praticiens de l'établissement actif (<c>getAgenda</c>, US-041, D7). <c>from</c> et <c>to</c> sont nullables pour que leur absence donne
/// <c>appointment.invalid_agenda_query</c> ; fenêtre de 42 jours au plus (vue mois sur six semaines).
/// </summary>
/// <param name="ProfessionalIds">Praticiens demandés, ou <see langword="null"/> : le praticien connecté (<c>practitioner</c>, <c>replacement</c>) ou tous ceux de l'établissement.</param>
/// <param name="SiteId">Site, ou <see langword="null"/> pour tous.</param>
/// <param name="From">Début de la période.</param>
/// <param name="To">Fin de la période.</param>
public sealed record GetAgendaQuery(IReadOnlyCollection<Guid>? ProfessionalIds, Guid? SiteId, DateTime? From, DateTime? To) : IQuery<Result<AgendaResponse>>;
