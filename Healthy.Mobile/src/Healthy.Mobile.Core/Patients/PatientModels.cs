namespace Healthy.Mobile.Core.Patients;

/// <summary>Statut du compte patient (<c>PatientProfile.status</c>).</summary>
public static class PatientStatuses
{
    /// <summary>Compte actif.</summary>
    public const string Active = "active";

    /// <summary>Suppression demandée : délai de 30 jours en cours (RG-007).</summary>
    public const string DeletionPending = "deletion_pending";
}

/// <summary>Contact d'urgence.</summary>
public sealed record EmergencyContactModel(string? Name, string? Phone);

/// <summary>Couverture déclarative (CMU ou assurance) ; <see cref="Verified"/> vaut toujours <see langword="false"/> au MVP (RG-006).</summary>
public sealed record CoverageModel(string Kind, string? Number, string? InsurerCode, DateOnly? ValidTo, bool Verified);

/// <summary>Responsable d'un proche (<c>DependentGuardian</c>, EVO-13-001) : ni téléphone ni identifiant de compte.</summary>
/// <param name="FirstName">Prénom.</param>
/// <param name="LastName">Nom.</param>
/// <param name="LegalRepresentative">Vrai pour un représentant légal, faux pour un aidant.</param>
/// <param name="Self">Vrai quand ce responsable est l'appelant.</param>
public sealed record DependentGuardianModel(string FirstName, string LastName, bool LegalRepresentative, bool Self);

/// <summary>Profil d'un patient ou d'un proche (<c>PatientProfile</c>) ; aucun champ n'est journalisé.</summary>
public sealed record PatientProfileModel
{
    /// <summary>Identifiant du patient.</summary>
    public Guid? Id { get; init; }

    /// <summary>Prénom.</summary>
    public string? FirstName { get; init; }

    /// <summary>Nom.</summary>
    public string? LastName { get; init; }

    /// <summary>Date de naissance.</summary>
    public DateOnly? DateOfBirth { get; init; }

    /// <summary>Genre.</summary>
    public string? Gender { get; init; }

    /// <summary>Téléphone du compte (E.164).</summary>
    public string? Phone { get; init; }

    /// <summary>Adresse e-mail facultative.</summary>
    public string? Email { get; init; }

    /// <summary>Adresse postale.</summary>
    public string? Address { get; init; }

    /// <summary>Code de la commune (référentiel de Directory).</summary>
    public string? CommuneCode { get; init; }

    /// <summary>Contact d'urgence.</summary>
    public EmergencyContactModel? EmergencyContact { get; init; }

    /// <summary>Couvertures déclarées.</summary>
    public IReadOnlyList<CoverageModel> Coverages { get; init; } = [];

    /// <summary>Statut du compte (<see cref="PatientStatuses"/>).</summary>
    public string? Status { get; init; }

    /// <summary>Date d'effet de la suppression demandée.</summary>
    public DateTimeOffset? DeletionEffectiveAt { get; init; }

    /// <summary>Date de la dernière annulation de suppression (RG-007), nulle si aucune.</summary>
    public DateTimeOffset? DeletionCancelledAt { get; init; }

    /// <summary>Champs manquants pour réserver (RG-005) : <c>firstName</c>, <c>lastName</c>, <c>dateOfBirth</c>, <c>gender</c>.</summary>
    public IReadOnlyList<string> MissingFields { get; init; } = [];

    /// <summary>Relation avec l'appelant (lecture comme proche).</summary>
    public string? Relationship { get; init; }

    /// <summary>Vrai si l'appelant est représentant légal de ce proche (faux : aidant).</summary>
    public bool? LegalRepresentative { get; init; }

    /// <summary>Responsables du proche (renseignés par la liste des proches seulement, EVO-13-001) ; vide sinon.</summary>
    public IReadOnlyList<DependentGuardianModel> Guardians { get; init; } = [];

    /// <summary>Vrai si le compte est en attente de suppression.</summary>
    public bool IsDeletionPending => Status == PatientStatuses.DeletionPending;
}

/// <summary>Saisie du profil (<c>PatientProfileInput</c>) ; le téléphone n'en fait pas partie (repris du compte, D6).</summary>
public sealed record PatientProfileForm(
    string FirstName,
    string LastName,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Email,
    string? Address,
    string? CommuneCode,
    EmergencyContactModel? EmergencyContact,
    IReadOnlyList<CoverageModel> Coverages);

/// <summary>Saisie d'un proche (<c>DependentInput</c>).</summary>
public sealed record DependentForm(string FirstName, string LastName, DateOnly DateOfBirth, string? Gender, string Relationship, bool LegalRepresentative);

/// <summary>Consentement accordé (éventuellement retiré).</summary>
public sealed record ConsentModel(Guid Id, string Kind, string Version, DateTimeOffset? GrantedAt, DateTimeOffset? RevokedAt)
{
    /// <summary>Vrai si le consentement est en vigueur.</summary>
    public bool IsActive => RevokedAt is null;
}

/// <summary>Consentements d'une personne (<c>Consents</c>).</summary>
public sealed record ConsentsModel(Guid? PatientId, bool ConsentsComplete, IReadOnlyList<ConsentModel> Items);

/// <summary>Texte et version d'un consentement en vigueur (<c>getConsentRequirements</c>, anonyme).</summary>
public sealed record ConsentRequirementModel(string Kind, string Version, bool Required, string Text);

/// <summary>Commune du référentiel de Directory.</summary>
public sealed record CommuneModel(string Code, string Label);

/// <summary>Demande de suppression enregistrée.</summary>
public sealed record DeletionRequestModel(DateTimeOffset? RequestedAt, DateTimeOffset? EffectiveAt);
