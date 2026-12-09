using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.ListMembers;

/// <summary>Liste les appartenances de l'établissement actif ; une invitation de plus de 7 jours est présentée avec le statut <c>expired</c>.</summary>
public sealed class ListMembersQueryHandler(IMembershipRepository memberships, IAccessGuard guard, IEstablishmentContext context, TimeProvider timeProvider)
    : IQueryHandler<ListMembersQuery, Result<IReadOnlyList<MembershipResponse>>>
{
    public async Task<Result<IReadOnlyList<MembershipResponse>>> HandleAsync(ListMembersQuery query, CancellationToken cancellationToken)
    {
        var scope = ActiveEstablishment.Resolve(context, guard.IsActiveEstablishment);
        if (scope.IsFailure)
            return Result.Failure<IReadOnlyList<MembershipResponse>>(scope.Error);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var items = await memberships.ListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<MembershipResponse>>(items.Select(m => m.ToResponse(now)).ToList());
    }
}
