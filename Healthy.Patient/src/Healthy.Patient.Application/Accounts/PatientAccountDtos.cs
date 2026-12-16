namespace Healthy.Patient.Application.Accounts;

/// <summary>Contact d'urgence (<c>EmergencyContact</c> du contrat).</summary>
/// <param name="Name">Nom.</param>
/// <param name="Phone">Téléphone.</param>
public sealed record EmergencyContactDto(string? Name, string? Phone);

/// <summary>Couverture déclarée (<c>Coverage</c> du contrat) ; <paramref name="Verified"/> vaut toujours <see langword="false"/> au MVP (RG-006).</summary>
/// <param name="Kind"><c>cmu</c> ou <c>insurance</c>.</param>
/// <param name="Number">Numéro.</param>
/// <param name="InsurerCode">Code de l'assureur.</param>
/// <param name="ValidTo">Fin de validité.</param>
/// <param name="Verified">Toujours <see langword="false"/>.</param>
public sealed record CoverageDto(string Kind, string Number, string? InsurerCode, DateOnly? ValidTo, bool Verified = false);

/// <summary>Profil patient (<c>PatientProfile</c> du contrat).</summary>
public sealed record PatientProfileResponse(
    Guid Id,
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? Gender,
    string? Phone,
    string? Email,
    string? CommuneCode,
    string? Address,
    EmergencyContactDto? EmergencyContact,
    string Status,
    DateTime? DeletionEffectiveAt,
    DateTime? DeletionCancelledAt,
    IReadOnlyList<string> MissingFields,
    string? Relationship,
    bool? LegalRepresentative,
    IReadOnlyList<CoverageDto> Coverages,
    IReadOnlyList<DependentGuardianDto>? Guardians = null);

/// <summary>Responsable d'une personne à charge (<c>DependentGuardian</c> du contrat, EVO-13-001) : ni téléphone ni identifiant de compte.</summary>
/// <param name="FirstName">Prénom.</param>
/// <param name="LastName">Nom.</param>
/// <param name="LegalRepresentative">Vrai pour un représentant légal, faux pour un aidant.</param>
/// <param name="Self">Vrai quand ce responsable est l'appelant.</param>
public sealed record DependentGuardianDto(string FirstName, string LastName, bool LegalRepresentative, bool Self);

/// <summary>Demande de suppression de compte (<c>DeletionRequest</c> du contrat).</summary>
/// <param name="RequestedAt">Date de la demande.</param>
/// <param name="EffectiveAt">Date d'effet (+30 jours).</param>
public sealed record DeletionRequestResponse(DateTime RequestedAt, DateTime EffectiveAt);

/// <summary>Résumé d'un compte pour la recherche du support (<c>PatientSummary</c> du contrat).</summary>
public sealed record PatientSummaryResponse(Guid Id, string DisplayName, DateOnly DateOfBirth, string PhoneMasked, string Status);

/// <summary>Fiche administrative d'un compte pour le support (<c>SupportPatientAccount</c> du contrat, RG-019).</summary>
public sealed record SupportPatientAccountResponse(
    Guid Id,
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string PhoneMasked,
    string Status,
    int DependentsCount,
    DateTime RegisteredAt);
