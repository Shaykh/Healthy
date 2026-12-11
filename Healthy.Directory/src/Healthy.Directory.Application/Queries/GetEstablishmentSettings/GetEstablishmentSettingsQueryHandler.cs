using Healthy.Directory.Application.Common;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.GetEstablishmentSettings;

/// <summary>ABAC <c>active-establishment</c> (404 hors portée), puis version en vigueur des paramètres (valeurs par défaut si aucune version n'existe).</summary>
public sealed class GetEstablishmentSettingsQueryHandler(IEstablishmentRepository repository, IAccessGuard accessGuard, TimeProvider timeProvider)
    : IQueryHandler<GetEstablishmentSettingsQuery, Result<EstablishmentSettingsResponse>>
{
    public async Task<Result<EstablishmentSettingsResponse>> HandleAsync(GetEstablishmentSettingsQuery query, CancellationToken cancellationToken)
    {
        var loaded = await EstablishmentScope.LoadActiveAsync(accessGuard.IsActiveEstablishment(query.EstablishmentId), repository, query.EstablishmentId, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<EstablishmentSettingsResponse>(loaded.Error);

        var settings = await repository.GetCurrentSettingsAsync(query.EstablishmentId, cancellationToken)
            ?? EstablishmentSettings.CreateDefault(query.EstablishmentId, timeProvider.GetUtcNow().UtcDateTime);
        return Result.Success(settings.ToResponse());
    }
}
