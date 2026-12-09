using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.AddSite;

/// <summary>Ajout d'un site à l'établissement actif (<c>addSite</c>, US-008) ; la position est facultative.</summary>
public sealed record AddSiteCommand(
    Guid EstablishmentId,
    string Name,
    string CommuneCode,
    string? NeighbourhoodCode,
    string? AddressLine,
    string? Landmark,
    double? Latitude,
    double? Longitude,
    string? OpeningHoursJson) : ICommand<Result<SiteResponse>>;
