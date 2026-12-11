using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.GetEstablishmentSettings;

/// <summary>Paramètres en vigueur de l'établissement actif (<c>getEstablishmentSettings</c>).</summary>
public sealed record GetEstablishmentSettingsQuery(Guid EstablishmentId) : IQuery<Result<EstablishmentSettingsResponse>>;
