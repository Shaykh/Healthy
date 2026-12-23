using Healthy.Appointment.Domain.Agenda;

namespace Healthy.Appointment.Domain.Repositories;

/// <summary>
/// Accès aux données de l'agenda (plages, périodes occupées, projections) dans l'établissement actif : la RLS et le filtre global bornent chaque lecture à l'établissement du
/// contexte. Les périodes occupées des autres établissements du praticien s'obtiennent en changeant de contexte (route publique des créneaux).
/// </summary>
public interface IAgendaRepository
{
    /// <summary>Plage par identifiant (établissement actif), ou <see langword="null"/>.</summary>
    Task<AvailabilityRule?> GetRuleAsync(Guid ruleId, CancellationToken cancellationToken = default);

    /// <summary>Plages de l'établissement actif, filtrées par praticien et site s'ils sont donnés (ordre : praticien, jour, début).</summary>
    Task<IReadOnlyList<AvailabilityRule>> ListRulesAsync(IReadOnlyCollection<Guid>? professionalIds, Guid? siteId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une plage (enregistrée par l'unité de travail).</summary>
    Task AddRuleAsync(AvailabilityRule rule, CancellationToken cancellationToken = default);

    /// <summary>Supprime une plage (enregistrée par l'unité de travail).</summary>
    void RemoveRule(AvailabilityRule rule);

    /// <summary>Période occupée par identifiant (établissement actif), ou <see langword="null"/>.</summary>
    Task<OccupiedSlot?> GetOccupiedAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Périodes occupées du praticien dans l'établissement actif qui recoupent <c>[from, to)</c>.</summary>
    Task<IReadOnlyList<OccupiedSlot>> ListOccupiedAsync(Guid professionalId, DateTime from, DateTime to, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une période occupée (enregistrée par l'unité de travail).</summary>
    Task AddOccupiedAsync(OccupiedSlot slot, CancellationToken cancellationToken = default);

    /// <summary>Supprime une période occupée (enregistrée par l'unité de travail).</summary>
    void RemoveOccupied(OccupiedSlot slot);

    /// <summary>Acte projeté par identifiant (établissement actif), ou <see langword="null"/>.</summary>
    Task<AgendaAct?> GetActAsync(Guid actId, CancellationToken cancellationToken = default);

    /// <summary>Actes projetés du praticien dans l'établissement actif (supprimés exclus).</summary>
    Task<IReadOnlyList<AgendaAct>> ListActsAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Actes projetés (supprimés exclus) des praticiens donnés ou, si <see langword="null"/>, de tout l'établissement actif (ressources de l'agenda).</summary>
    Task<IReadOnlyList<AgendaAct>> ListActsAsync(IReadOnlyCollection<Guid>? professionalIds, CancellationToken cancellationToken = default);

    /// <summary>Appartenances projetées de l'établissement actif (ressources de l'agenda).</summary>
    Task<IReadOnlyList<AgendaPractitioner>> ListMembershipsAsync(CancellationToken cancellationToken = default);

    /// <summary>Sites projetés de l'établissement actif (ressources de l'agenda).</summary>
    Task<IReadOnlyList<AgendaSite>> ListSitesAsync(CancellationToken cancellationToken = default);

    /// <summary>États transverses des professionnels donnés (hors RLS).</summary>
    Task<IReadOnlyList<ProfessionalState>> ListProfessionalStatesAsync(IReadOnlyCollection<Guid> professionalIds, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un acte projeté.</summary>
    Task AddActAsync(AgendaAct act, CancellationToken cancellationToken = default);

    /// <summary>Appartenance projetée par identifiant (établissement actif), ou <see langword="null"/>.</summary>
    Task<AgendaPractitioner?> GetMembershipAsync(Guid membershipId, CancellationToken cancellationToken = default);

    /// <summary>Appartenances projetées du professionnel dans l'établissement actif.</summary>
    Task<IReadOnlyList<AgendaPractitioner>> ListMembershipsAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une appartenance projetée.</summary>
    Task AddMembershipAsync(AgendaPractitioner membership, CancellationToken cancellationToken = default);

    /// <summary>État transverse d'un professionnel (hors RLS), ou <see langword="null"/>.</summary>
    Task<ProfessionalState?> GetProfessionalStateAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute l'état d'un professionnel.</summary>
    Task AddProfessionalStateAsync(ProfessionalState state, CancellationToken cancellationToken = default);

    /// <summary>Paramètres de réservation de l'établissement actif, ou <see langword="null"/> s'il n'en a pas reçu.</summary>
    Task<BookingSettings?> GetSettingsAsync(CancellationToken cancellationToken = default);

    /// <summary>Ajoute les paramètres d'un établissement.</summary>
    Task AddSettingsAsync(BookingSettings settings, CancellationToken cancellationToken = default);

    /// <summary>Site projeté par identifiant (établissement actif), ou <see langword="null"/>.</summary>
    Task<AgendaSite?> GetSiteAsync(Guid siteId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un site projeté.</summary>
    Task AddSiteAsync(AgendaSite site, CancellationToken cancellationToken = default);

    /// <summary>Blocages (périodes <c>blocked</c>) de l'établissement actif qui recoupent <c>[from, to)</c>, pour les praticiens donnés ou, si <see langword="null"/>, tous (agenda, D7).</summary>
    Task<IReadOnlyList<OccupiedSlot>> ListBlocksAsync(IReadOnlyCollection<Guid>? professionalIds, DateTime from, DateTime to, CancellationToken cancellationToken = default);

    /// <summary>Tous les blocages (périodes <c>blocked</c>) du praticien dans l'établissement actif, passés et futurs (suppression à la révocation de l'appartenance).</summary>
    Task<IReadOnlyList<OccupiedSlot>> ListAllBlocksAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Dernières prochaines disponibilités publiées du praticien dans l'établissement actif (une ligne par site).</summary>
    Task<IReadOnlyList<NextAvailability>> ListNextAvailabilitiesAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Praticiens de l'établissement actif dont une valeur publiée n'est pas nulle (rattrapage de la tâche horaire quand leur dernière plage a disparu).</summary>
    Task<IReadOnlyList<Guid>> ListProfessionalsWithPublishedValueAsync(CancellationToken cancellationToken = default);

    /// <summary>Ajoute la valeur publiée d'un site (enregistrée par l'unité de travail).</summary>
    Task AddNextAvailabilityAsync(NextAvailability availability, CancellationToken cancellationToken = default);
}
