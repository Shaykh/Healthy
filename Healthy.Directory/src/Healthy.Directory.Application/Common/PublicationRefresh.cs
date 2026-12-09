using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;

namespace Healthy.Directory.Application.Common;

/// <summary>Recalcul de la publication d'un établissement (RG-013, D10) après un changement de projection ; à appeler dans le contexte de l'établissement.</summary>
internal static class PublicationRefresh
{
    /// <summary>
    /// Compte les praticiens vérifiés membres actifs et fait passer l'établissement entre <c>verified</c> et <c>published</c> si nécessaire.
    /// Sans effet si l'établissement n'est pas (encore) connu.
    /// </summary>
    /// <returns><see langword="true"/> si le statut a changé.</returns>
    public static async Task<bool> RunAsync(IEstablishmentRepository repository, IUnitOfWork unitOfWork, Guid establishmentId, CancellationToken cancellationToken)
    {
        var establishment = await repository.GetAsync(establishmentId, cancellationToken);
        if (establishment is null)
            return false;

        var practitioners = await repository.CountVerifiedActivePractitionersAsync(establishmentId, cancellationToken);
        if (!establishment.RefreshPublication(practitioners))
            return false;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
