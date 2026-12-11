using System.Text.Json;

namespace Healthy.Directory.Application.DTOs;

/// <summary>Établissement (<c>Establishment</c> du contrat).</summary>
public sealed record EstablishmentResponse(
    Guid Id,
    string Name,
    string Kind,
    string Status,
    string? LegalId,
    string? Phone,
    string? RejectionReason,
    IReadOnlyList<string> PublicationBlockers);

/// <summary>Établissement d'une liste (<c>EstablishmentSummary</c> du contrat).</summary>
public sealed record EstablishmentSummaryResponse(Guid Id, string Name, string Kind, string Status);

/// <summary>Position géographique (<c>GeoPoint</c> du contrat).</summary>
public sealed record GeoPointResponse(double Latitude, double Longitude);

/// <summary>
/// Site (<c>Site</c> du contrat) : <paramref name="OpeningHours"/> rend les horaires tels que saisis, <paramref name="Complete"/>
/// indique si le site est complet au sens de RG-012, condition de la soumission de l'établissement.
/// </summary>
public sealed record SiteResponse(
    Guid Id,
    string Name,
    string Commune,
    string? Neighbourhood,
    string? AddressLine,
    string? Landmark,
    GeoPointResponse? Location,
    JsonElement? OpeningHours,
    bool Complete);

/// <summary>Paramètres d'un établissement (<c>EstablishmentSettings</c> du contrat).</summary>
public sealed record EstablishmentSettingsResponse(
    int BookingHorizonDays,
    int MinimumNoticeHours,
    int FreeCancellationHours,
    bool OnSitePaymentAllowed,
    int DepositPercent,
    IReadOnlyList<string> Reminders,
    int Version,
    DateTime EffectiveFrom);

/// <summary>Référence d'un justificatif déposé (<c>DocumentRef</c> du contrat).</summary>
public sealed record DocumentRefResponse(Guid Id, string Kind);

/// <summary>Élément de la file de vérification (<c>Verification</c> du contrat).</summary>
public sealed record VerificationResponse(Guid SubjectId, string SubjectKind, string DisplayName, DateTime SubmittedAt, IReadOnlyList<Guid> DocumentIds);

/// <summary>Dossier d'un établissement pour le back-office (<c>EstablishmentVerificationFile</c> du contrat).</summary>
public sealed record EstablishmentVerificationFileResponse(
    EstablishmentResponse Establishment,
    IReadOnlyList<SiteResponse> Sites,
    IReadOnlyList<DocumentRefResponse> Documents);

/// <summary>Entrée d'un référentiel (<c>ReferentialItem</c> du contrat).</summary>
public sealed record ReferentialItemResponse(string Code, string Label, string? ParentCode, bool Active, bool? RequiresOrderRegistration);
