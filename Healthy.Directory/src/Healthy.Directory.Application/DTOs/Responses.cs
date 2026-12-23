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

/// <summary>Entrée de résultat de recherche (<c>DirectoryEntry</c> du contrat) ; les champs nuls sont absents de la réponse JSON.</summary>
public sealed record DirectoryEntryResponse(
    Guid Id,
    string Kind,
    Guid SiteId,
    string DisplayName,
    IReadOnlyList<string> Specialties,
    string Commune,
    string? Neighbourhood,
    string? Landmark,
    int? DistanceMeters,
    int? FeeMinXof,
    bool AcceptsCmu,
    IReadOnlyList<string> Modes,
    bool Verified,
    bool Sponsored,
    DateTime? NextAvailableAt,
    GeoPointResponse? Location)
{
    /// <summary>
    /// Représentation JSON de l'entrée : les valeurs nulles sont omises (<c>distanceMeters</c> sans position, <c>nextAvailableAt</c> sans disponibilité) et, si
    /// <paramref name="fields"/> n'est pas vide, seuls ces champs sont renvoyés avec <c>id</c> et <c>kind</c> (mode « données réduites », RG-027). Les noms inconnus sont ignorés.
    /// </summary>
    public IReadOnlyDictionary<string, object?> ToFieldMap(IReadOnlySet<string>? fields)
    {
        var all = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["id"] = Id,
            ["kind"] = Kind,
            ["siteId"] = SiteId,
            ["displayName"] = DisplayName,
            ["specialties"] = Specialties,
            ["commune"] = Commune,
            ["neighbourhood"] = Neighbourhood,
            ["landmark"] = Landmark,
            ["distanceMeters"] = DistanceMeters,
            ["feeMinXof"] = FeeMinXof,
            ["acceptsCmu"] = AcceptsCmu,
            ["modes"] = Modes,
            ["verified"] = Verified,
            ["sponsored"] = Sponsored,
            ["nextAvailableAt"] = NextAvailableAt,
            ["location"] = Location
        };

        return all
            .Where(pair => pair.Value is not null && (fields is not { Count: > 0 } || pair.Key is "id" or "kind" || fields.Contains(pair.Key)))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    }
}

/// <summary>Page de résultats (<c>PagedDirectoryEntries</c> du contrat).</summary>
public sealed record PagedDirectoryResponse(IReadOnlyList<DirectoryEntryResponse> Items, int Page, int PageSize, int TotalCount);

/// <summary>Lieu d'exercice publié (<c>PublicSite</c> du contrat).</summary>
public sealed record PublicSiteResponse(
    Guid Id,
    Guid EstablishmentId,
    string EstablishmentName,
    string Name,
    string Commune,
    string? Neighbourhood,
    string? AddressLine,
    string? Landmark,
    GeoPointResponse? Location,
    JsonElement? OpeningHours);

/// <summary>Acte publié (<c>PublicAct</c> du contrat).</summary>
public sealed record PublicActResponse(Guid Id, Guid EstablishmentId, string Label, int DurationMinutes, int FeeXof, int DepositXof, bool CmuCovered, bool OnlineBooking);

/// <summary>Praticien publié d'un établissement (<c>PublicPractitionerSummary</c> du contrat).</summary>
public sealed record PublicPractitionerSummaryResponse(Guid Id, string DisplayName, IReadOnlyList<string> Specialties, bool Verified);

/// <summary>Fiche publique d'un praticien (<c>ProfessionalPublicProfile</c> du contrat).</summary>
public sealed record ProfessionalPublicProfileResponse(
    Guid Id,
    string DisplayName,
    string? Profession,
    IReadOnlyList<string> Specialties,
    string? Gender,
    string? Bio,
    bool Verified,
    IReadOnlyList<PublicSiteResponse> PracticeSites,
    IReadOnlyList<PublicActResponse> Acts,
    int? FeeMinXof,
    IReadOnlyList<string> AcceptedPaymentMeans);

/// <summary>Fiche publique d'un établissement (<c>EstablishmentPublicProfile</c> du contrat).</summary>
public sealed record EstablishmentPublicProfileResponse(
    Guid Id,
    string Name,
    string Kind,
    bool Verified,
    IReadOnlyList<PublicSiteResponse> Sites,
    IReadOnlyList<string> Services,
    bool AcceptsCmu,
    IReadOnlyList<string> AcceptedPaymentMeans,
    IReadOnlyList<PublicPractitionerSummaryResponse> Practitioners);
