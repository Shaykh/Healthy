namespace Healthy.Appointment.Domain.Agenda;

/// <summary>Plage en conflit (RG-033) : jour, heures et indicateur d'établissement ; jamais l'identifiant ni le nom d'un autre établissement.</summary>
/// <param name="Weekday">Jour ISO, 1 (lundi) à 7 (dimanche).</param>
/// <param name="StartTime">Début, heure locale.</param>
/// <param name="EndTime">Fin, heure locale.</param>
/// <param name="SameEstablishment">La plage en conflit appartient à l'établissement actif.</param>
public sealed record AvailabilityConflict(int Weekday, TimeOnly StartTime, TimeOnly EndTime, bool SameEstablishment);
