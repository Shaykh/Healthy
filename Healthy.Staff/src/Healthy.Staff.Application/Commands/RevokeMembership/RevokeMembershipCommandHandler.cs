using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Commands.RevokeMembership;

/// <summary>
/// Passe l'appartenance à <c>revoked</c> (RG-017 : refusé pour le dernier administrateur actif, <c>staff.last_establishment_admin</c>) et publie
/// <c>staff.membership-changed</c> ; <c>404</c> pour une appartenance hors de l'établissement actif.
/// </summary>
public sealed class RevokeMembershipCommandHandler(
    IMembershipRepository memberships,
    IAccessGuard guard,
    IEstablishmentContext context,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RevokeMembershipCommand, Result>
{
    public async Task<Result> HandleAsync(RevokeMembershipCommand command, CancellationToken cancellationToken)
    {
        var scope = ActiveEstablishment.Resolve(context, guard.IsActiveEstablishment);
        if (scope.IsFailure)
            return Result.Failure(scope.Error);

        var membership = await memberships.GetAsync(command.MembershipId, cancellationToken);
        if (membership is null)
            return Result.Failure(StaffErrors.MembershipNotFound(command.MembershipId));

        var isLastAdmin = membership.IsActiveAdmin && await memberships.CountActiveAdminsAsync(cancellationToken) <= 1;
        var revoked = membership.Revoke(isLastAdmin);
        if (revoked.IsFailure)
            return revoked;

        var now = timeProvider.GetUtcNow().UtcDateTime;
        await memberships.SyncLinkAsync(membership, cancellationToken);
        await outboxWriter.EnqueueAsync(MembershipEvents.RoutingKey, MembershipEvents.Changed(membership, now), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
