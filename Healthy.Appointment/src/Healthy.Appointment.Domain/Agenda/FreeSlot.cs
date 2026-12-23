namespace Healthy.Appointment.Domain.Agenda;

/// <summary>Créneau libre calculé (D3) : identifiant déterministe, site, acte et période UTC.</summary>
public sealed record FreeSlot(Guid Id, Guid ProfessionalId, Guid SiteId, Guid ActId, DateTime Start, DateTime End);
