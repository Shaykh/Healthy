namespace Healthy.Staff.Application.DTOs;

/// <summary>Référence d'un justificatif (<c>DocumentRef</c> du contrat) : identifiant et type, sans métadonnée de fichier.</summary>
public sealed record DocumentRefResponse(Guid Id, string Kind);

/// <summary>Profil professionnel (<c>ProfessionalProfile</c> du contrat).</summary>
public sealed record ProfessionalResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Profession,
    IReadOnlyList<string> SpecialtyCodes,
    string VerificationStatus,
    string? RejectionReason,
    string? OrderNumber,
    string? Gender,
    string? Bio,
    IReadOnlyList<DocumentRefResponse> Documents);

/// <summary>Élément de la file de vérification (<c>Verification</c> du contrat).</summary>
public sealed record VerificationSummaryResponse(Guid SubjectId, string SubjectKind, string DisplayName, DateTime? SubmittedAt, IReadOnlyList<Guid> DocumentIds);

/// <summary>Appartenance ou invitation (<c>Membership</c> du contrat).</summary>
public sealed record MembershipResponse(
    Guid Id,
    Guid? ProfessionalId,
    Guid EstablishmentId,
    IReadOnlyList<string> Roles,
    string Status,
    string? ProfessionalEmail,
    DateTime? ExpiresAt);

/// <summary>Compte professionnel vu par le support (<c>SupportProfessionalAccount</c> du contrat) : ni justificatif ni motif de refus.</summary>
public sealed record SupportProfessionalAccountResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string Profession,
    string VerificationStatus,
    IReadOnlyList<MembershipResponse> Memberships);

/// <summary>Professionnel d'un résultat de recherche du back-office (<c>AdminProfessionalSummary</c> du contrat) : ni justificatif, ni motif, ni appartenance.</summary>
public sealed record AdminProfessionalSummaryResponse(Guid Id, string FirstName, string LastName, string Email, string Profession, string VerificationStatus);

/// <summary>Acte (<c>Act</c> du contrat).</summary>
public sealed record ActResponse(Guid Id, Guid ProfessionalId, string Label, int DurationMinutes, int FeeXof, int DepositXof, bool CmuCovered);
