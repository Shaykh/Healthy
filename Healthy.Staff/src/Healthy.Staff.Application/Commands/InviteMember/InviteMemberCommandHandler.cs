using System.Net.Mail;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Abstractions;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Commands.InviteMember;

/// <summary>
/// Invite un professionnel dans l'établissement actif : jeton à usage unique préfixé par l'établissement (seule l'empreinte de sa partie aléatoire est conservée),
/// valable 7 jours (RG-017) ; <c>practitioner</c> réservé à un professionnel déjà vérifié (RG-011). Publie <c>staff.member-invited</c> (adresse et lien : classé
/// <c>personal</c>, consommé par Notification seule) et <c>staff.membership-changed</c>. Le jeton et l'adresse ne sont jamais journalisés.
/// </summary>
public sealed class InviteMemberCommandHandler(
    IMembershipRepository memberships,
    IProfessionalRepository professionals,
    IAccessGuard guard,
    IEstablishmentContext context,
    ICurrentUser user,
    IInvitationLinkBuilder links,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<InviteMemberCommand, Result<MembershipResponse>>
{
    public async Task<Result<MembershipResponse>> HandleAsync(InviteMemberCommand command, CancellationToken cancellationToken)
    {
        var scope = ActiveEstablishment.Resolve(context, guard.IsActiveEstablishment);
        if (scope.IsFailure)
            return Result.Failure<MembershipResponse>(scope.Error);

        var email = Professional.NormaliseEmail(command.ProfessionalEmail);
        if (!MailAddress.TryCreate(email, out var address) || address.Address != email)
            return Result.Failure<MembershipResponse>(StaffErrors.InvalidEmail);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var open = await memberships.FindOpenByEmailAsync(email, cancellationToken);
        if (open.Any(m => m.EffectiveStatus(now) is MembershipStatus.Invited or MembershipStatus.Active))
            return Result.Failure<MembershipResponse>(StaffErrors.AlreadyMember);

        var professional = (await professionals.FindByEmailAsync(email, cancellationToken)).FirstOrDefault();
        var token = InvitationToken.Generate(scope.Value);
        var invited = Membership.Invite(scope.Value, email, command.Roles, professional?.Id, professional?.IsVerified == true, token.Hash, user.Subject ?? string.Empty, now);
        if (invited.IsFailure)
            return Result.Failure<MembershipResponse>(invited.Error);

        var membership = invited.Value;
        await memberships.AddAsync(membership, cancellationToken);
        await memberships.SyncLinkAsync(membership, cancellationToken);
        await outboxWriter.EnqueueAsync(
            "staff.member-invited",
            new MemberInvitedIntegrationEvent
            {
                MembershipId = membership.Id,
                Email = email,
                Roles = membership.Roles.ToList(),
                ExpiresAt = membership.ExpiresAt!.Value,
                InvitationLink = links.Build(token.Value),
                EstablishmentId = scope.Value,
                OccurredOn = now
            },
            cancellationToken);
        await outboxWriter.EnqueueAsync(MembershipEvents.RoutingKey, MembershipEvents.Changed(membership, now), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(membership.ToResponse(now));
    }
}
