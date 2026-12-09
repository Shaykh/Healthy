using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Commands.InviteMember;

/// <summary>Invite un professionnel dans l'établissement actif (<c>inviteMember</c>, POL-111, RG-017) ; l'établissement vient de l'en-tête <c>X-Establishment-Id</c>.</summary>
public sealed record InviteMemberCommand(string ProfessionalEmail, IReadOnlyList<string> Roles) : ICommand<Result<MembershipResponse>>;
