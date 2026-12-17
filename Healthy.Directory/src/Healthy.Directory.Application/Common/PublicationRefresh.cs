using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;

namespace Healthy.Directory.Application.Common;

/// <summary>Recalcul de la publication d'un établissement (RG-013, D10) après un changement de projection ; à appeler dans le contexte de l'établissement.</summary>
internal static class PublicationRefresh
{
    /// <summary>
    /// Compte les praticiens vérifiés membres actifs et fait passer l'établissement entre <c>verified</c> et <c>published</c> si nécessaire.
    /// Recalcule ensuite la projection de recherche de l'établissement (D3).
    /// </summary>
    /// <returns><see langword="true"/> si le statut a changé.</returns>
    public static async Task<bool> RunAsync(IEstablishmentRepository repository, IUnitOfWork unitOfWork, ISearchProjector projector, Guid establishmentId, CancellationToken cancellationToken)
    {
        var changed = false;
        var establishment = await repository.GetAsync(establishmentId, cancellationToken);
        if (establishment is not null)
        {
            var practitioners = await repository.CountVerifiedActivePractitionersAsync(establishmentId, cancellationToken);
            if (establishment.RefreshPublication(practitioners))
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
                changed = true;
            }
        }

        // La projection de recherche est recalculée après chaque événement qui touche l'établissement, publication changée ou non (D3).
        await projector.RebuildEstablishmentAsync(establishmentId, cancellationToken);
        return changed;
    }
}
