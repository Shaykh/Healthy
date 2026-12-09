using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Commands.UpdateMemberRoles;

/// <summary>
/// Change les rôles d'un membre de l'établissement actif. L'appartenance est lue sous la RLS : celle d'un autre établissement est introuvable (<c>404</c>).
/// RG-011 (<c>practitioner</c> pour un professionnel vérifié) et RG-017 (le dernier administrateur actif ne perd pas son rôle). Publie <c>staff.membership-changed</c>.
/// </summary>
public sealed class UpdateMemberRolesCommandHandler(
    IMembershipRepository memberships,
    IProfessionalRepository professionals,
    IAccessGuard guard,
    IEstablishmentContext context,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpdateMemberRolesCommand, Result<MembershipResponse>>
{
    public async Task<Result<MembershipResponse>> HandleAsync(UpdateMemberRolesCommand command, CancellationToken cancellationToken)
    {
        var scope = ActiveEstablishment.Resolve(context, guard.IsActiveEstablishment);
        if (scope.IsFailure)
            return Result.Failure<MembershipResponse>(scope.Error);

        var membership = await memberships.GetAsync(command.MembershipId, cancellationToken);
        if (membership is null)
            return Result.Failure<MembershipResponse>(StaffErrors.MembershipNotFound(command.MembershipId));

        var verified = false;
        if (membership.ProfessionalId is { } professionalId)
            verified = (await professionals.GetAsync(professionalId, cancellationToken))?.IsVerified == true;

        var isLastAdmin = membership.IsActiveAdmin && await memberships.CountActiveAdminsAsync(cancellationToken) <= 1;
        var changed = membership.ChangeRoles(command.Roles, verified, isLastAdmin);
        if (changed.IsFailure)
            return Result.Failure<MembershipResponse>(changed.Error);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        await memberships.SyncLinkAsync(membership, cancellationToken);
        await outboxWriter.EnqueueAsync(MembershipEvents.RoutingKey, MembershipEvents.Changed(membership, now), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(membership.ToResponse(now));
    }
}
