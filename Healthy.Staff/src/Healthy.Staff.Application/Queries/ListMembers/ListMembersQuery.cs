using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Queries.ListMembers;

/// <summary>Membres et invitations de l'établissement actif (<c>listMembers</c>, POL-111).</summary>
public sealed record ListMembersQuery : IQuery<Result<IReadOnlyList<MembershipResponse>>>;
