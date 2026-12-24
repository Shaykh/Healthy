using Healthy.Appointment.Domain.Booking;

namespace Healthy.Appointment.Domain.Repositories;

/// <summary>Projection des fiches publiées (<c>directory.listing-changed</c>, D8), hors RLS.</summary>
public interface IListingRepository
{
    /// <summary>Fiche d'une cible, ou <see langword="null"/> si aucun événement n'est encore reçu.</summary>
    Task<ListingEntry?> GetAsync(string kind, Guid targetId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une fiche.</summary>
    Task AddAsync(ListingEntry entry, CancellationToken cancellationToken = default);
}

/// <summary>Liste d'attente et offres (D12), sous RLS par patient (le patient actif et les personnes à sa charge) ; les lectures « système » ne servent qu'aux portées nommées.</summary>
public interface IWaitlistRepository
{
    /// <summary>Ajoute une inscription.</summary>
    Task AddAsync(WaitlistEntry entry, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une offre.</summary>
    Task AddOfferAsync(WaitlistOffer offer, CancellationToken cancellationToken = default);

    /// <summary>Inscription par identifiant dans la portée du patient actif (lui-même ou une personne à sa charge, par la RLS), ou <see langword="null"/>.</summary>
    Task<WaitlistEntry?> GetEntryAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Inscriptions actives (non retirées, non satisfaites, non échues) des patients donnés, de la plus récente à la plus ancienne.</summary>
    Task<IReadOnlyList<WaitlistEntry>> ListActiveEntriesAsync(IReadOnlyCollection<Guid> patientIds, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>Inscription active du patient pour le praticien, ou <see langword="null"/>.</summary>
    Task<WaitlistEntry?> GetActiveEntryAsync(Guid patientId, Guid professionalId, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>Offre par identifiant dans la portée du patient actif (le destinataire ou son responsable), ou <see langword="null"/>.</summary>
    Task<WaitlistOffer?> GetOfferAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary><b>Portée système.</b> Inscriptions actives, de tous les patients, du praticien dont la fenêtre contient <c>start</c>, de la plus ancienne à la plus récente, sans offre déjà faite pour ce créneau.</summary>
    Task<IReadOnlyList<WaitlistEntry>> ListCandidatesAsync(Guid professionalId, DateTime start, Guid slotId, DateTime now, CancellationToken cancellationToken = default);

    /// <summary><b>Portée système.</b> Offres ouvertes échues à l'instant donné, verrouillées (<c>FOR UPDATE SKIP LOCKED</c>, dans la transaction de <see cref="IWaitlistOfferGate"/>), au plus <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<WaitlistOffer>> ClaimExpiredOffersAsync(DateTime now, int limit, CancellationToken cancellationToken = default);
}

/// <summary>
/// Porte de la tâche périodique des offres (D12) : exécute le travail dans une transaction de la stratégie de reprise, pour que les lignes verrouillées par
/// <see cref="IWaitlistRepository.ClaimExpiredOffersAsync"/> le restent jusqu'à l'enregistrement (avec plusieurs instances, chaque offre n'est traitée qu'une fois).
/// </summary>
public interface IWaitlistOfferGate
{
    /// <summary>Exécute <paramref name="work"/> dans la transaction et la valide ; renvoie le nombre d'offres traitées.</summary>
    Task<int> RunAsync(Func<CancellationToken, Task<int>> work, CancellationToken cancellationToken = default);
}

/// <summary>Liens de responsabilité projetés (<c>guardianships</c>) : personnes à charge d'un responsable.</summary>
public interface IGuardianshipDirectory
{
    /// <summary>Identifiants des personnes à charge dont <paramref name="guardianPatientId"/> est responsable (liens non retirés).</summary>
    Task<IReadOnlyList<Guid>> ListDependentIdsAsync(Guid guardianPatientId, CancellationToken cancellationToken = default);
}
