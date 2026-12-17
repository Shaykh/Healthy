using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Domain;

/// <summary>
/// Professionnel de la plateforme (table transverse : un professionnel peut exercer dans plusieurs établissements). Porte le cycle de vie de la vérification
/// (§ 3 des spécifications « Comptes ») : <c>draft</c> → <c>pending</c> → <c>verified</c> ou <c>rejected</c> ; <c>rejected</c> → <c>pending</c> ; <c>verified</c> ↔ <c>suspended</c>.
/// Sans rapport avec l'agrégat hérité <c>Staff</c> (D6). Les actions renvoient un <see cref="Result"/>.
/// </summary>
public sealed class Professional : AggregateRoot
{
    private Professional()
    {
    }

    /// <summary>Identifiant Keycloak (<c>sub</c>), unique.</summary>
    public string KeycloakUserId { get; private set; } = string.Empty;

    /// <summary>Adresse e-mail (minuscules) ; vide tant qu'elle n'est pas connue (profil créé par la création d'un établissement).</summary>
    public string Email { get; private set; } = string.Empty;

    /// <summary>Prénom.</summary>
    public string FirstName { get; private set; } = string.Empty;

    /// <summary>Nom.</summary>
    public string LastName { get; private set; } = string.Empty;

    /// <summary>Genre, facultatif : <c>female</c> ou <c>male</c> (liste fermée, <see cref="Genders"/>) ; <see langword="null"/> si non renseigné.</summary>
    public string? Gender { get; private set; }

    /// <summary>Code de la profession (référentiel <c>professions</c>) ; vide pour un profil non renseigné.</summary>
    public string Profession { get; private set; } = string.Empty;

    /// <summary>Codes des spécialités (référentiel <c>specialties</c>).</summary>
    public IReadOnlyList<string> SpecialtyCodes { get; private set; } = [];

    /// <summary>Numéro d'inscription à l'Ordre.</summary>
    public string? OrderNumber { get; private set; }

    /// <summary>Présentation, facultative.</summary>
    public string? Bio { get; private set; }

    /// <summary>Statut de vérification.</summary>
    public VerificationStatus Status { get; private set; } = VerificationStatus.Draft;

    /// <summary>Motif du dernier refus (RG-014).</summary>
    public string? RejectionReason { get; private set; }

    /// <summary>Motif de la suspension en cours.</summary>
    public string? SuspensionReason { get; private set; }

    /// <summary>Fin prévue de la suspension, informative.</summary>
    public DateTime? SuspendedUntil { get; private set; }

    /// <summary>Date de la dernière soumission.</summary>
    public DateTime? SubmittedAt { get; private set; }

    /// <summary>Date de la dernière vérification.</summary>
    public DateTime? VerifiedAt { get; private set; }

    /// <summary>Identifiant Keycloak de la vérificatrice.</summary>
    public string? VerifiedBy { get; private set; }

    /// <summary>Date du premier renseignement du profil (publication de <c>staff.professional-registered</c>) ; <see langword="null"/> pour un profil minimal.</summary>
    public DateTime? RegisteredAt { get; private set; }

    /// <summary>Nom affiché sur la fiche publique : prénom puis nom.</summary>
    public string DisplayName => $"{FirstName} {LastName}".Trim();

    /// <summary>Professionnel vérifié (RG-011).</summary>
    public bool IsVerified => Status == VerificationStatus.Verified;

    /// <summary>Crée un profil minimal (premier accès par la création d'un établissement ou l'acceptation d'une invitation).</summary>
    public static Professional CreateShell(string keycloakUserId, string? email) => new()
    {
        KeycloakUserId = keycloakUserId,
        Email = NormaliseEmail(email)
    };

    /// <summary>Adresse e-mail normalisée : espaces retirés, minuscules.</summary>
    public static string NormaliseEmail(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>
    /// Renseigne le profil. Un profil <c>pending</c> ou <c>verified</c> dont la profession ou le numéro d'Ordre change repasse à <c>draft</c> (re-soumission, D6).
    /// </summary>
    /// <returns>Succès, avec <see langword="true"/> si cet appel est le premier renseignement du profil (publication de l'événement d'inscription).</returns>
    public Result<bool> UpdateProfile(
        string firstName, string lastName, string? gender, string profession, IReadOnlyList<string> specialtyCodes, string? orderNumber, string? bio, string? email, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName))
            return Result.Failure<bool>(StaffErrors.InvalidProfile("The first name and the last name are required."));
        if (string.IsNullOrWhiteSpace(profession))
            return Result.Failure<bool>(StaffErrors.InvalidProfile("The profession is required."));

        var normalisedGender = Genders.Normalise(gender);
        if (!Genders.IsValid(normalisedGender))
            return Result.Failure<bool>(StaffErrors.InvalidProfile("The gender must be 'female' or 'male'."));

        var newOrderNumber = Clean(orderNumber);
        var verifiedFieldsChanged = Profession != profession.Trim() || !string.Equals(OrderNumber, newOrderNumber, StringComparison.Ordinal);
        if (verifiedFieldsChanged && Status is VerificationStatus.Pending or VerificationStatus.Verified)
        {
            Status = VerificationStatus.Draft;
            VerifiedAt = null;
            VerifiedBy = null;
            SubmittedAt = null;
        }

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        Gender = normalisedGender;
        Profession = profession.Trim();
        SpecialtyCodes = specialtyCodes.ToList();
        OrderNumber = newOrderNumber;
        Bio = Clean(bio);
        EnsureEmail(email);
        UpdatedAt = now;

        var firstRegistration = RegisteredAt is null;
        RegisteredAt ??= now;
        return Result.Success(firstRegistration);
    }

    /// <summary>Aligne l'adresse e-mail sur celle du jeton (source de vérité) quand elle est fournie.</summary>
    public void EnsureEmail(string? email)
    {
        var normalised = NormaliseEmail(email);
        if (normalised.Length > 0)
            Email = normalised;
    }

    /// <summary>
    /// Soumet le profil à la vérification (RG-010) depuis <c>draft</c> ou <c>rejected</c> : numéro d'Ordre si la profession en exige un, puis diplôme, pièce d'identité
    /// et inscription à l'Ordre (profession à Ordre) ou autorisation d'exercer (profession sans Ordre).
    /// </summary>
    /// <param name="documentKinds">Types de justificatifs déposés.</param>
    /// <param name="requiresOrderRegistration">La profession exige une inscription à un Ordre (référentiel <c>professions</c>).</param>
    /// <param name="now">Instant de la soumission.</param>
    public Result Submit(IEnumerable<string> documentKinds, bool requiresOrderRegistration, DateTime now)
    {
        if (Status is not (VerificationStatus.Draft or VerificationStatus.Rejected))
            return Result.Failure(StaffErrors.InvalidTransition(Status.ToCode(), "submit"));
        if (string.IsNullOrWhiteSpace(Profession) || string.IsNullOrWhiteSpace(FirstName) || string.IsNullOrWhiteSpace(LastName))
            return Result.Failure(StaffErrors.InvalidProfile("The profile must be completed before submission."));
        if (requiresOrderRegistration && string.IsNullOrWhiteSpace(OrderNumber))
            return Result.Failure(StaffErrors.MissingOrderNumber);

        var present = documentKinds.ToHashSet(StringComparer.Ordinal);
        var missing = new List<string>();
        if (!present.Contains(DocumentKinds.Diploma))
            missing.Add(DocumentKinds.Diploma);
        if (!present.Contains(DocumentKinds.Identity))
            missing.Add(DocumentKinds.Identity);
        if (requiresOrderRegistration)
        {
            if (!present.Contains(DocumentKinds.OrderRegistration))
                missing.Add(DocumentKinds.OrderRegistration);
        }
        else if (!present.Contains(DocumentKinds.PracticeAuthorisation) && !present.Contains(DocumentKinds.OrderRegistration))
        {
            missing.Add(DocumentKinds.PracticeAuthorisation);
        }

        if (missing.Count > 0)
            return Result.Failure(StaffErrors.MissingDocument(missing));

        Status = VerificationStatus.Pending;
        SubmittedAt = now;
        RejectionReason = null;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Valide le profil (<c>pending</c> → <c>verified</c>) ou lève la suspension (<c>suspended</c> → <c>verified</c>, D10).</summary>
    public Result Verify(string verifiedBy, DateTime now)
    {
        if (Status is not (VerificationStatus.Pending or VerificationStatus.Suspended))
            return Result.Failure(StaffErrors.InvalidTransition(Status.ToCode(), "verify"));

        Status = VerificationStatus.Verified;
        VerifiedAt = now;
        VerifiedBy = verifiedBy;
        RejectionReason = null;
        SuspensionReason = null;
        SuspendedUntil = null;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Refuse le profil en examen (<c>pending</c> → <c>rejected</c>) ; le motif est obligatoire (RG-014).</summary>
    public Result Reject(string? reason, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure(StaffErrors.ReasonRequired);
        if (Status != VerificationStatus.Pending)
            return Result.Failure(StaffErrors.InvalidTransition(Status.ToCode(), "reject"));

        Status = VerificationStatus.Rejected;
        RejectionReason = reason.Trim();
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Suspend un professionnel vérifié (RG-015) ; le motif est obligatoire.</summary>
    public Result Suspend(string? reason, DateTime? until, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure(StaffErrors.ReasonRequired);
        if (Status != VerificationStatus.Verified)
            return Result.Failure(StaffErrors.InvalidTransition(Status.ToCode(), "suspend"));

        Status = VerificationStatus.Suspended;
        SuspensionReason = reason.Trim();
        SuspendedUntil = until;
        UpdatedAt = now;
        return Result.Success();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
