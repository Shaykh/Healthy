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

namespace Healthy.Staff.Application.Commands.AcceptInvitation;

/// <summary>
/// Accepte l'invitation (RG-017). Le préfixe du jeton désigne l'établissement : son contexte est positionné avant tout accès (la RLS cache le reste), puis la
/// partie aléatoire est retrouvée par son empreinte et comparée en temps constant. Un jeton inconnu, mal formé ou une adresse différente de celle de l'invitation
/// donnent la même réponse (<c>404</c> <c>staff.invitation_not_found</c>). Un compte sans profil reçoit un profil minimal (adresse du jeton). Publie
/// <c>staff.membership-changed</c> (statut <c>active</c>) : le claim <c>establishments</c> suit de façon asynchrone.
/// </summary>
public sealed class AcceptInvitationCommandHandler(
    IMembershipRepository memberships,
    IProfessionalRepository professionals,
    ICurrentUser user,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<AcceptInvitationCommand, Result<MembershipResponse>>
{
    public async Task<Result<MembershipResponse>> HandleAsync(AcceptInvitationCommand command, CancellationToken cancellationToken)
    {
        if (!user.IsAuthenticated || user.Subject is null)
            return Result.Failure<MembershipResponse>(Error.Unauthenticated("An authenticated professional is required."));
        if (!InvitationToken.TryParse(command.Token, out var establishmentId, out var secret))
            return Result.Failure<MembershipResponse>(StaffErrors.InvitationNotFound);

        using (contextAccessor.Use(establishmentId))
        {
            var membership = await memberships.GetByTokenHashAsync(InvitationToken.HashSecret(secret), cancellationToken);
            var accountEmail = Professional.NormaliseEmail(user.Email);
            if (membership is null || !InvitationToken.Matches(membership.TokenHash, secret) || accountEmail.Length == 0 || accountEmail != membership.Email)
                return Result.Failure<MembershipResponse>(StaffErrors.InvitationNotFound);

            var professional = await professionals.GetByKeycloakUserIdAsync(user.Subject, cancellationToken);
            if (professional is null)
            {
                professional = Professional.CreateShell(user.Subject, user.Email);
                await professionals.AddAsync(professional, cancellationToken);
            }

            var now = timeProvider.GetUtcNow().UtcDateTime;
            var accepted = membership.Accept(professional.Id, professional.IsVerified, now);
            if (accepted.IsFailure)
                return Result.Failure<MembershipResponse>(accepted.Error);

            await memberships.SyncLinkAsync(membership, cancellationToken);
            await outboxWriter.EnqueueAsync(MembershipEvents.RoutingKey, MembershipEvents.Changed(membership, now), cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success(membership.ToResponse(now));
        }
    }
}
