using System.Text.Json;

namespace Healthy.Directory.Api.Contracts;

/// <summary>Corps de <c>createEstablishment</c> et <c>updateEstablishment</c> (<c>EstablishmentInput</c> du contrat).</summary>
public sealed record EstablishmentRequest(string? Name, string? Kind, string? LegalId, string? Phone);

/// <summary>Position d'un site (<c>GeoPoint</c> du contrat).</summary>
public sealed record GeoPointRequest(double Latitude, double Longitude);

/// <summary>Corps de <c>addSite</c> (<c>SiteInput</c> du contrat) ; <c>openingHours</c> est un objet JSON libre.</summary>
public sealed record SiteRequest(
    string? Name,
    string? CommuneCode,
    string? NeighbourhoodCode,
    string? AddressLine,
    string? Landmark,
    GeoPointRequest? Location,
    JsonElement? OpeningHours);

/// <summary>Corps de <c>rejectEstablishment</c> (<c>RejectionInput</c> du contrat).</summary>
public sealed record RejectionRequest(string? Reason);

/// <summary>Corps de <c>suspendEstablishment</c> (<c>SuspensionInput</c> du contrat).</summary>
public sealed record SuspensionRequest(string? Reason, DateTime? Until, bool CancelUpcomingAppointments);

/// <summary>Corps de <c>updateEstablishmentSettings</c> (<c>EstablishmentSettings</c> du contrat) ; une valeur absente garde la valeur en vigueur.</summary>
public sealed record SettingsRequest(
    int? BookingHorizonDays,
    int? MinimumNoticeHours,
    int? FreeCancellationHours,
    bool? OnSitePaymentAllowed,
    int? DepositPercent,
    IReadOnlyList<string>? Reminders);

/// <summary>Corps de <c>upsertReferential</c> (<c>ReferentialItem</c> du contrat) ; le code vient du chemin.</summary>
public sealed record ReferentialRequest(string? Label, string? ParentCode, bool? Active, bool? RequiresOrderRegistration);
