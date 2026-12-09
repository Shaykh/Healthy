using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Shared.Infrastructure.Authorization;

/// <summary>
/// Implémentation de <see cref="IAccessGuard"/> : compare les identifiants de la ressource à ceux de l'utilisateur (<see cref="ICurrentUser"/>) et à
/// l'établissement actif (<see cref="IEstablishmentContext"/>). Un utilisateur anonyme n'a aucune portée.
/// </summary>
/// <param name="user">Utilisateur courant.</param>
/// <param name="establishmentContext">Contexte d'établissement (déjà validé par le middleware : appartenance au claim <c>establishments</c>).</param>
/// <param name="guardianshipReader">Port des délégations.</param>
public sealed class AccessGuard(ICurrentUser user, IEstablishmentContext establishmentContext, IGuardianshipReader guardianshipReader) : IAccessGuard
{
    /// <inheritdoc />
    public Result IsSelf(Guid patientId) =>
        user.IsAuthenticated && user.PatientId is { } own && own == patientId ? Result.Success() : Result.Failure(AccessGuardErrors.OutOfScope);

    /// <inheritdoc />
    public Result IsSelfProfessional(Guid professionalId) =>
        user.IsAuthenticated && user.ProfessionalId is { } own && own == professionalId ? Result.Success() : Result.Failure(AccessGuardErrors.OutOfScope);

    /// <inheritdoc />
    public async Task<Result> IsSelfOrGuardianAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        if (IsSelf(patientId).IsSuccess)
            return Result.Success();

        if (user.IsAuthenticated && user.PatientId is { } own && await guardianshipReader.IsGuardianAsync(own, patientId, cancellationToken))
            return Result.Success();

        return Result.Failure(AccessGuardErrors.OutOfScope);
    }

    /// <inheritdoc />
    public Result IsActiveEstablishment(Guid establishmentId) =>
        user.IsAuthenticated && establishmentContext.EstablishmentId is { } active && active == establishmentId
            ? Result.Success()
            : Result.Failure(AccessGuardErrors.OutOfScope);

    /// <inheritdoc />
    public Result IsOwnAgenda(Guid professionalId)
    {
        if (!user.IsAuthenticated)
            return Result.Failure(AccessGuardErrors.OutOfScope);

        var roles = user.ActiveEstablishmentRoles;
        if (roles.Contains(Roles.EstablishmentAdmin))
            return Result.Success();

        return roles.Contains(Roles.Practitioner) && user.ProfessionalId is { } own && own == professionalId
            ? Result.Success()
            : Result.Failure(AccessGuardErrors.OutOfScope);
    }
}
