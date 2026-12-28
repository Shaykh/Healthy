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

/// <summary>Consentements et profils projetés pour les contrôles de réservation (US-003 c1, US-005 c1), hors RLS.</summary>
public interface IBookingEligibilityRepository
{
    /// <summary>Vrai si le patient a au moins un consentement au traitement des données non retiré.</summary>
    Task<bool> HasActiveConsentAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Consentement projeté, ou <see langword="null"/>.</summary>
    Task<BookingConsent?> GetConsentAsync(Guid consentId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un consentement.</summary>
    Task AddConsentAsync(BookingConsent consent, CancellationToken cancellationToken = default);

    /// <summary>Retire toutes les lignes de consentement du patient (compte supprimé).</summary>
    Task RemoveConsentsAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Profil projeté, ou <see langword="null"/>.</summary>
    Task<BookingProfile?> GetProfileAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un profil.</summary>
    Task AddProfileAsync(BookingProfile profile, CancellationToken cancellationToken = default);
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

    /// <summary>Inscription au statut actif du patient pour le praticien, échue ou non (celle que compte l'index unique), ou <see langword="null"/>.</summary>
    Task<WaitlistEntry?> GetStoredActiveEntryAsync(Guid patientId, Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary><b>Portée système.</b> Inscriptions au statut actif d'un patient, échues comprises.</summary>
    Task<IReadOnlyList<WaitlistEntry>> ListStoredActiveEntriesAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary><b>Portée système.</b> Offres ouvertes d'un créneau.</summary>
    Task<IReadOnlyList<WaitlistOffer>> ListOpenOffersForSlotAsync(Guid slotId, CancellationToken cancellationToken = default);

    /// <summary><b>Portée système.</b> Offres ouvertes d'un patient.</summary>
    Task<IReadOnlyList<WaitlistOffer>> ListOpenOffersOfPatientAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Offre par identifiant dans la portée du patient actif (le destinataire ou son responsable), ou <see langword="null"/>.</summary>
    Task<WaitlistOffer?> GetOfferAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary><b>Portée système.</b> Dernière offre suivie d'une réservation du patient pour ce créneau, ou <see langword="null"/> (inscription à solder à la confirmation).</summary>
    Task<WaitlistOffer?> GetConsumedOfferAsync(Guid patientId, Guid slotId, CancellationToken cancellationToken = default);

    /// <summary><b>Portée système.</b> Inscriptions actives, de tous les patients, du praticien dont la fenêtre contient <c>start</c>, de la plus ancienne à la plus récente, sans offre déjà faite pour cette libération de ce créneau.</summary>
    Task<IReadOnlyList<WaitlistEntry>> ListCandidatesAsync(Guid professionalId, DateTime start, Guid slotId, Guid releaseId, DateTime now, CancellationToken cancellationToken = default);

    /// <summary><b>Portée système.</b> Offres ouvertes échues à l'instant donné, verrouillées (<c>FOR UPDATE SKIP LOCKED</c>, dans la transaction de <see cref="IWaitlistOfferGate"/>), au plus <paramref name="limit"/>, hors <paramref name="excluded"/>.</summary>
    Task<IReadOnlyList<WaitlistOffer>> ClaimExpiredOffersAsync(DateTime now, int limit, IReadOnlyCollection<Guid> excluded, CancellationToken cancellationToken = default);
}

/// <summary>
/// Porte de la tâche périodique des offres (D12) : exécute le travail dans une transaction de la stratégie de reprise, pour que les lignes verrouillées par
/// <see cref="IWaitlistRepository.ClaimExpiredOffersAsync"/> le restent jusqu'à l'enregistrement (avec plusieurs instances, chaque offre n'est traitée qu'une fois).
/// </summary>
public interface IWaitlistOfferGate
{
    /// <summary>Exécute <paramref name="work"/> dans la transaction et la valide ; renvoie le nombre d'offres traitées.</summary>
    Task<int> RunAsync(Func<CancellationToken, Task<int>> work, CancellationToken cancellationToken = default);

    /// <summary>
    /// Applique la portée RLS de l'établissement à la connexion déjà ouverte par la transaction : les variables de session ne sont posées qu'à l'ouverture, et la tâche n'en connaît
    /// l'établissement qu'après avoir verrouillé l'offre. Sans effet hors de <see cref="RunAsync"/>.
    /// </summary>
    Task UseEstablishmentAsync(Guid establishmentId, CancellationToken cancellationToken = default);
}

/// <summary>Liens de responsabilité projetés (<c>guardianships</c>) : personnes à charge d'un responsable.</summary>
public interface IGuardianshipDirectory
{
    /// <summary>Identifiants des personnes à charge dont <paramref name="guardianPatientId"/> est responsable (liens non retirés).</summary>
    Task<IReadOnlyList<Guid>> ListDependentIdsAsync(Guid guardianPatientId, CancellationToken cancellationToken = default);
}
