using System.Text.Json;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Domain;

namespace Healthy.Directory.Application.Mappings;

/// <summary>Conversions des entités du domaine vers les réponses du contrat.</summary>
internal static class DirectoryMappings
{
    public static EstablishmentResponse ToResponse(this Establishment establishment, IReadOnlyList<string> publicationBlockers) => new(
        establishment.Id,
        establishment.Name,
        establishment.Kind,
        establishment.Status.ToCode(),
        establishment.LegalId,
        establishment.Phone,
        establishment.RejectionReason,
        publicationBlockers);

    public static EstablishmentSummaryResponse ToSummary(this Establishment establishment) =>
        new(establishment.Id, establishment.Name, establishment.Kind, establishment.Status.ToCode());

    public static SiteResponse ToResponse(this Site site) => new(
        site.Id,
        site.Name,
        site.CommuneCode,
        site.NeighbourhoodCode,
        site.AddressLine,
        site.Landmark,
        site.Latitude is { } latitude && site.Longitude is { } longitude ? new GeoPointResponse(latitude, longitude) : null,
        OpeningHoursOf(site.OpeningHoursJson),
        site.IsComplete);

    /// <summary>Horaires stockés en JSON (colonne <c>jsonb</c>) rendus comme objet ; absents si non renseignés.</summary>
    private static JsonElement? OpeningHoursOf(string? openingHoursJson)
    {
        if (string.IsNullOrWhiteSpace(openingHoursJson))
            return null;
        using var document = JsonDocument.Parse(openingHoursJson);
        return document.RootElement.Clone();
    }

    public static EstablishmentSettingsResponse ToResponse(this EstablishmentSettings settings) => new(
        settings.BookingHorizonDays,
        settings.MinimumNoticeHours,
        settings.FreeCancellationHours,
        settings.OnSitePaymentAllowed,
        settings.DepositPercent,
        settings.Reminders,
        settings.Version,
        settings.EffectiveFrom);

    /// <summary>Lieu d'exercice publié, d'après une ligne de la projection de recherche (aucune donnée non publique).</summary>
    public static PublicSiteResponse ToPublicSite(this SearchEntry entry) => new(
        entry.SiteId,
        entry.EstablishmentId,
        entry.EstablishmentName,
        entry.SiteName,
        entry.CommuneCode,
        entry.NeighbourhoodCode,
        entry.AddressLine,
        entry.Landmark,
        entry.Latitude is { } latitude && entry.Longitude is { } longitude ? new GeoPointResponse(latitude, longitude) : null,
        OpeningHoursOf(entry.OpeningHoursJson));

    public static ReferentialItemResponse ToResponse(this ReferentialEntry entry) =>
        new(entry.Code, entry.Label, entry.ParentCode, entry.Active, entry.RequiresOrderRegistration);
}
