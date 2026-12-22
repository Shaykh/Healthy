using Healthy.Appointment.Domain.Agenda;

namespace Healthy.Appointment.Domain.Repositories;

/// <summary>
/// Lecture de la vue système <c>professional_availability_windows</c> (D5) : plages d'un praticien dans <b>tous</b> les établissements, pour refuser un chevauchement
/// entre établissements (RG-033) et pour retrouver les établissements d'un praticien (créneaux publics). Seul accès d'Appointment hors de la RLS (deux vues figées : plages et périodes occupées).
/// </summary>
public interface IProfessionalWindowsReader
{
    /// <summary>Plages du praticien, tous établissements confondus.</summary>
    Task<IReadOnlyList<AvailabilityWindow>> ListAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Périodes occupées du praticien (rendez-vous, retenues, blocages) qui recoupent <c>[from, to[</c>, <b>tous établissements confondus</b> (RG-033, D3) : début et fin seulement,
    /// ni établissement, ni site, ni état, ni motif. Lues par la vue système <c>professional_occupied_periods</c>.
    /// </summary>
    Task<IReadOnlyList<(DateTime Start, DateTime End)>> ListOccupiedPeriodsAsync(Guid professionalId, DateTime from, DateTime to, CancellationToken cancellationToken = default);

    /// <summary>
    /// Couples (établissement, praticien) qui ont au moins une plage, sans autre colonne que celles déjà exposées par la vue : sert à la tâche horaire de recalcul des prochaines
    /// disponibilités (D8).
    /// </summary>
    Task<IReadOnlyList<(Guid EstablishmentId, Guid ProfessionalId)>> ListProfessionalEstablishmentsAsync(CancellationToken cancellationToken = default);
}
