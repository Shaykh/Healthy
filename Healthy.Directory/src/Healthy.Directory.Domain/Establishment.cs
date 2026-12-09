using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Domain;

/// <summary>
/// Établissement (racine d'agrégat, <c>id</c> = <c>establishment_id</c>, DAT § 7). Porte le cycle de vie de la vérification (§ 3 des spécifications « Comptes ») :
/// <c>draft</c> → <c>pending_verification</c> → <c>verified</c> ou <c>rejected</c> ; <c>verified</c> → <c>published</c> (RG-013) ; <c>suspended</c> ↔ <c>verified</c>.
/// Les actions renvoient un <see cref="Result"/> et ne lèvent pas d'exception métier.
/// </summary>
public sealed class Establishment : AggregateRoot
{
    private Establishment()
    {
    }

    /// <summary>Nom public.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Type (<see cref="EstablishmentKinds"/>).</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Identifiant légal (RCCM, numéro d'autorisation…), facultatif.</summary>
    public string? LegalId { get; private set; }

    /// <summary>Téléphone de l'établissement, facultatif.</summary>
    public string? Phone { get; private set; }

    /// <summary>Statut du cycle de vie.</summary>
    public EstablishmentStatus Status { get; private set; } = EstablishmentStatus.Draft;

    /// <summary>Motif du dernier refus (RG-014), présent quand le statut est <see cref="EstablishmentStatus.Rejected"/>.</summary>
    public string? RejectionReason { get; private set; }

    /// <summary>Motif de la suspension en cours.</summary>
    public string? SuspensionReason { get; private set; }

    /// <summary>Fin prévue de la suspension, ou <see langword="null"/>.</summary>
    public DateTime? SuspendedUntil { get; private set; }

    /// <summary>Date de la dernière soumission.</summary>
    public DateTime? SubmittedAt { get; private set; }

    /// <summary>Date de la dernière vérification.</summary>
    public DateTime? VerifiedAt { get; private set; }

    /// <summary>Identifiant Keycloak du créateur (RG-016).</summary>
    public string CreatedByKeycloakUserId { get; private set; } = string.Empty;

    /// <summary>Crée un établissement en brouillon.</summary>
    /// <param name="name">Nom public (obligatoire).</param>
    /// <param name="kind">Type, parmi <see cref="EstablishmentKinds.All"/>.</param>
    /// <param name="legalId">Identifiant légal.</param>
    /// <param name="phone">Téléphone.</param>
    /// <param name="createdByKeycloakUserId">Identifiant Keycloak du créateur.</param>
    public static Result<Establishment> Create(string name, string kind, string? legalId, string? phone, string createdByKeycloakUserId)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure<Establishment>(DirectoryErrors.InvalidName);
        if (!EstablishmentKinds.All.Contains(kind))
            return Result.Failure<Establishment>(DirectoryErrors.InvalidKind(kind));

        return Result.Success(new Establishment
        {
            Name = name.Trim(),
            Kind = kind,
            LegalId = Clean(legalId),
            Phone = Clean(phone),
            CreatedByKeycloakUserId = createdByKeycloakUserId
        });
    }

    /// <summary>Modifie les informations ; refusé pendant l'examen (<c>pending_verification</c>) et la suspension.</summary>
    public Result Update(string name, string kind, string? legalId, string? phone)
    {
        if (Status is EstablishmentStatus.PendingVerification or EstablishmentStatus.Suspended)
            return Result.Failure(DirectoryErrors.InvalidTransition(Status, "update"));
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure(DirectoryErrors.InvalidName);
        if (!EstablishmentKinds.All.Contains(kind))
            return Result.Failure(DirectoryErrors.InvalidKind(kind));

        Name = name.Trim();
        Kind = kind;
        LegalId = Clean(legalId);
        Phone = Clean(phone);
        UpdatedAt = DateTime.UtcNow;
        return Result.Success();
    }

    /// <summary>
    /// Soumet l'établissement à la vérification (RG-012) depuis <c>draft</c> ou <c>rejected</c> : exige un site complet puis l'autorisation déposée.
    /// </summary>
    /// <param name="hasCompleteSite">Au moins un site complet (<see cref="Site.IsComplete"/>).</param>
    /// <param name="hasAuthorisation">Autorisation d'ouverture ou d'exercice déposée (connue par <c>compliance.verification-document-added</c>).</param>
    /// <param name="now">Instant de la soumission.</param>
    public Result Submit(bool hasCompleteSite, bool hasAuthorisation, DateTime now)
    {
        if (Status is not (EstablishmentStatus.Draft or EstablishmentStatus.Rejected))
            return Result.Failure(DirectoryErrors.InvalidTransition(Status, "submit"));
        if (!hasCompleteSite)
            return Result.Failure(DirectoryErrors.MissingSite);
        if (!hasAuthorisation)
            return Result.Failure(DirectoryErrors.MissingAuthorisation);

        Status = EstablishmentStatus.PendingVerification;
        SubmittedAt = now;
        RejectionReason = null;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// Valide l'établissement (<c>pending_verification</c> → <c>verified</c>) ou lève sa suspension (<c>suspended</c> → <c>verified</c>, D10).
    /// L'appelant enchaîne <see cref="RefreshPublication"/> pour la publication (RG-013).
    /// </summary>
    public Result Verify(DateTime now)
    {
        if (Status is not (EstablishmentStatus.PendingVerification or EstablishmentStatus.Suspended))
            return Result.Failure(DirectoryErrors.InvalidTransition(Status, "verify"));

        Status = EstablishmentStatus.Verified;
        VerifiedAt = now;
        SuspensionReason = null;
        SuspendedUntil = null;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Refuse l'établissement en examen (<c>pending_verification</c> → <c>rejected</c>) ; le motif est obligatoire (RG-014).</summary>
    public Result Reject(string reason, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure(DirectoryErrors.ReasonRequired);
        if (Status != EstablishmentStatus.PendingVerification)
            return Result.Failure(DirectoryErrors.InvalidTransition(Status, "reject"));

        Status = EstablishmentStatus.Rejected;
        RejectionReason = reason.Trim();
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Suspend un établissement <c>verified</c> ou <c>published</c> (RG-015) ; le motif est obligatoire.</summary>
    public Result Suspend(string reason, DateTime? until, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure(DirectoryErrors.ReasonRequired);
        if (Status is not (EstablishmentStatus.Verified or EstablishmentStatus.Published))
            return Result.Failure(DirectoryErrors.InvalidTransition(Status, "suspend"));

        Status = EstablishmentStatus.Suspended;
        SuspensionReason = reason.Trim();
        SuspendedUntil = until;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// Applique RG-013 (D10) : un établissement <c>verified</c> devient <c>published</c> dès qu'il compte un praticien vérifié membre actif, et revient à
    /// <c>verified</c> quand il n'en a plus. Sans effet dans les autres statuts.
    /// </summary>
    /// <param name="verifiedActivePractitioners">Nombre de praticiens vérifiés, membres actifs.</param>
    /// <returns><see langword="true"/> si le statut a changé.</returns>
    public bool RefreshPublication(int verifiedActivePractitioners)
    {
        switch (Status)
        {
            case EstablishmentStatus.Verified when verifiedActivePractitioners > 0:
                Status = EstablishmentStatus.Published;
                UpdatedAt = DateTime.UtcNow;
                return true;
            case EstablishmentStatus.Published when verifiedActivePractitioners == 0:
                Status = EstablishmentStatus.Verified;
                UpdatedAt = DateTime.UtcNow;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Raisons pour lesquelles un établissement <c>verified</c> n'est pas <c>published</c> (US-009 critère 2).</summary>
    public IReadOnlyList<string> PublicationBlockers(int verifiedActivePractitioners) =>
        Status == EstablishmentStatus.Verified && verifiedActivePractitioners == 0 ? [PublicationBlocker.NoVerifiedPractitioner] : [];

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Valeurs de <c>publicationBlockers</c> du contrat.</summary>
public static class PublicationBlocker
{
    /// <summary>Aucun praticien vérifié n'est membre actif (RG-013).</summary>
    public const string NoVerifiedPractitioner = "no_verified_practitioner";
}
