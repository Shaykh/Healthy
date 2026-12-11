using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Common;

/// <summary>Contrôle commun aux handlers qui agissent au titre de l'établissement actif.</summary>
internal static class EstablishmentScope
{
    /// <summary>
    /// Chargement après le contrôle ABAC <c>active-establishment</c> (<c>IAccessGuard</c>, appelé par le handler) : <see cref="AccessGuardErrors.OutOfScope"/> (404) si l'établissement n'est pas l'établissement actif,
    /// <c>directory.establishment_not_found</c> (404) s'il n'existe pas.
    /// </summary>
    public static async Task<Result<Establishment>> LoadActiveAsync(Result access, IEstablishmentRepository repository, Guid establishmentId, CancellationToken cancellationToken)
    {
        if (access.IsFailure)
            return Result.Failure<Establishment>(access.Error);

        var establishment = await repository.GetAsync(establishmentId, cancellationToken);
        return establishment is null
            ? Result.Failure<Establishment>(DirectoryErrors.EstablishmentNotFound(establishmentId))
            : Result.Success(establishment);
    }

    /// <summary>Raisons de non-publication, lues seulement pour un établissement <c>verified</c>.</summary>
    public static async Task<IReadOnlyList<string>> BlockersAsync(IEstablishmentRepository repository, Establishment establishment, CancellationToken cancellationToken)
    {
        if (establishment.Status != EstablishmentStatus.Verified)
            return [];

        var practitioners = await repository.CountVerifiedActivePractitionersAsync(establishment.Id, cancellationToken);
        return establishment.PublicationBlockers(practitioners);
    }
}
