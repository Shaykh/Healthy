using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Application.Common;

/// <summary>Résolution de l'établissement actif (en-tête <c>X-Establishment-Id</c>, validé par la Gateway) et contrôle ABAC <c>active-establishment</c>.</summary>
internal static class ActiveEstablishment
{
    /// <summary>
    /// Établissement actif, ou <see cref="AccessGuardErrors.OutOfScope"/> (404) s'il n'y en a pas ou si le contrôle <c>IAccessGuard.IsActiveEstablishment</c> (appelé par le handler, règle 11.A.1) le refuse.
    /// </summary>
    public static Result<Guid> Resolve(IEstablishmentContext context, Func<Guid, Result> activeEstablishmentCheck)
    {
        if (context.EstablishmentId is not { } establishmentId)
            return Result.Failure<Guid>(AccessGuardErrors.OutOfScope);

        var access = activeEstablishmentCheck(establishmentId);
        return access.IsFailure ? Result.Failure<Guid>(access.Error) : Result.Success(establishmentId);
    }
}
