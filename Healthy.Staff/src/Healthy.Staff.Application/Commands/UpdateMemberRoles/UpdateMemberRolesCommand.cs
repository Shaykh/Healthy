using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Commands.UpdateMemberRoles;

/// <summary>Remplace les rôles d'un membre de l'établissement actif (<c>updateMemberRoles</c>, POL-111, RG-011, RG-017).</summary>
public sealed record UpdateMemberRolesCommand(Guid MembershipId, IReadOnlyList<string> Roles) : ICommand<Result<MembershipResponse>>;
