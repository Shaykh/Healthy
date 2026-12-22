using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAgendaResources;

/// <summary>Ressources de l'agenda de l'établissement actif (<c>getAgendaResources</c>) : sites, praticiens et actes, selon les droits de lecture de l'agenda (POL-153).</summary>
/// <param name="ProfessionalId">Praticien dont on veut les actes, ou <see langword="null"/> pour tous ceux de la portée de l'utilisateur.</param>
public sealed record GetAgendaResourcesQuery(Guid? ProfessionalId) : IQuery<Result<AgendaResourcesResponse>>;
