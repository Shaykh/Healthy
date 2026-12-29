using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Domain.Repositories;

/// <summary>
/// Accès aux rendez-vous de la plateforme (itération 16). La double portée RLS (D6) borne chaque lecture : établissement actif (professionnels) ou patient actif (et personnes à sa charge).
/// Les lectures « patient » sont explicites (identifiants demandés) et ne dépendent pas du seul filtre global.
/// </summary>
public interface IAppointmentRepository
{
    /// <summary>Ajoute un rendez-vous (enregistré par l'unité de travail).</summary>
    Task AddAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default);

    /// <summary>Rendez-vous par identifiant dans la portée courante (établissement ou patient et personnes à charge), ou <see langword="null"/>.</summary>
    Task<AppointmentAggregate?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Rendez-vous des patients donnés, tous établissements confondus : <c>upcoming</c> (actifs à venir, du plus proche) ou passés et annulés (du plus récent).</summary>
    Task<(IReadOnlyList<AppointmentAggregate> Items, int TotalCount)> ListForPatientsAsync(
        IReadOnlyCollection<Guid> patientIds, bool upcoming, DateTime now, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Nombre de rendez-vous futurs actifs du patient avec le praticien, tous établissements confondus (RG-035).</summary>
    Task<int> CountUpcomingActiveAsync(Guid patientId, Guid professionalId, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>Rendez-vous actif du patient qui recoupe la période (hors <paramref name="excludeId"/>), tous établissements confondus.</summary>
    Task<bool> HasActiveOverlapAsync(Guid patientId, DateTime start, DateTime end, Guid? excludeId, CancellationToken cancellationToken = default);

    /// <summary>Rendez-vous de l'établissement actif dans <c>[from, to)</c>, pour les praticiens donnés ou, si <see langword="null"/>, tous (agenda, D9).</summary>
    Task<IReadOnlyList<AppointmentAggregate>> ListByRangeAsync(IReadOnlyCollection<Guid>? professionalIds, DateTime from, DateTime to, CancellationToken cancellationToken = default);

    /// <summary>
    /// <b>Sous la portée système, motif <c>ProfessionalSuspension</c></b> (toutes les lignes, sans établissement actif) : établissements où le praticien a au moins un rendez-vous actif à venir, retrouvés par les rendez-vous eux-mêmes
    /// (D10 : une plage supprimée depuis la réservation ne doit pas soustraire le rendez-vous à l'annulation).
    /// </summary>
    Task<IReadOnlyList<Guid>> ListEstablishmentsWithUpcomingActiveAsync(Guid professionalId, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>Rendez-vous actifs à venir de l'établissement actif, pour un praticien ou, si <see langword="null"/>, tous (suspension, D10).</summary>
    Task<IReadOnlyList<AppointmentAggregate>> ListUpcomingActiveAsync(Guid? professionalId, DateTime now, CancellationToken cancellationToken = default);

    /// <summary><b>Sous la portée système, motif <c>AccountDeletion</c></b> : établissements où le patient a au moins un rendez-vous, quel qu'en soit le statut.</summary>
    Task<IReadOnlyList<Guid>> ListEstablishmentsOfPatientAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>
    /// <b>Sous la portée système, motif <c>PaymentHoldExpiry</c></b> : rendez-vous <c>pending_payment</c> dont la retenue est échue, tous établissements confondus, les plus anciens d'abord.
    /// </summary>
    Task<IReadOnlyList<(Guid AppointmentId, Guid EstablishmentId)>> ListExpiredHoldsAsync(DateTime now, int batchSize, CancellationToken cancellationToken = default);

    /// <summary>Tous les rendez-vous du patient dans l'établissement donné, du plus ancien au plus récent (suppression de compte).</summary>
    Task<IReadOnlyList<AppointmentAggregate>> ListOfPatientAsync(Guid patientId, Guid establishmentId, CancellationToken cancellationToken = default);
}
