using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.GetInvitation;

/// <summary>
/// Lit l'invitation : même démarche que l'acceptation (contexte de l'établissement du jeton, empreinte, comparaison en temps constant, adresse du compte). Jeton inconnu,
/// mal formé ou adresse différente : <c>404</c> <c>staff.invitation_not_found</c>. Une invitation de plus de 7 jours est renvoyée avec le statut <c>expired</c>.
/// </summary>
public sealed class GetInvitationQueryHandler(IMembershipRepository memberships, ICurrentUser user, IEstablishmentContextAccessor contextAccessor, TimeProvider timeProvider)
    : IQueryHandler<GetInvitationQuery, Result<MembershipResponse>>
{
    public async Task<Result<MembershipResponse>> HandleAsync(GetInvitationQuery query, CancellationToken cancellationToken)
    {
        if (!user.IsAuthenticated)
            return Result.Failure<MembershipResponse>(Error.Unauthenticated("An authenticated professional is required."));
        if (!InvitationToken.TryParse(query.Token, out var establishmentId, out var secret))
            return Result.Failure<MembershipResponse>(StaffErrors.InvitationNotFound);

        using (contextAccessor.Use(establishmentId))
        {
            var membership = await memberships.GetByTokenHashAsync(InvitationToken.HashSecret(secret), cancellationToken);
            var accountEmail = Professional.NormaliseEmail(user.Email);
            if (membership is null || !InvitationToken.Matches(membership.TokenHash, secret) || accountEmail.Length == 0 || accountEmail != membership.Email)
                return Result.Failure<MembershipResponse>(StaffErrors.InvitationNotFound);

            return Result.Success(membership.ToResponse(timeProvider.GetUtcNow().UtcDateTime));
        }
    }
}
