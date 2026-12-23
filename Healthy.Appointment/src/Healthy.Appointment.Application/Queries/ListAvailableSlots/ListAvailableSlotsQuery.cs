using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.ListAvailableSlots;

/// <summary>
/// Créneaux libres d'un praticien pour un acte (<c>listAvailableSlots</c>, route publique, US-030). Les paramètres obligatoires sont nullables pour que leur absence
/// donne <c>appointment.invalid_slot_query</c> ; fenêtre par défaut : 7 jours à partir de maintenant, 31 jours au plus.
/// </summary>
public sealed record ListAvailableSlotsQuery(Guid? ProfessionalId, Guid? ActId, Guid? SiteId, DateTime? From, DateTime? To) : IQuery<Result<IReadOnlyList<SlotResponse>>>;
