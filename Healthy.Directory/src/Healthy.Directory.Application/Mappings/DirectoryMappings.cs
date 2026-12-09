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
        site.Latitude is { } latitude && site.Longitude is { } longitude ? new GeoPointResponse(latitude, longitude) : null);

    public static EstablishmentSettingsResponse ToResponse(this EstablishmentSettings settings) => new(
        settings.BookingHorizonDays,
        settings.MinimumNoticeHours,
        settings.FreeCancellationHours,
        settings.OnSitePaymentAllowed,
        settings.DepositPercent,
        settings.Reminders,
        settings.Version,
        settings.EffectiveFrom);

    public static ReferentialItemResponse ToResponse(this ReferentialEntry entry) =>
        new(entry.Code, entry.Label, entry.ParentCode, entry.Active, entry.RequiresOrderRegistration);
}
