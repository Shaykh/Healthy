using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Commands.AcceptInvitation;

/// <summary>Accepte une invitation (<c>acceptInvitation</c>, POL-140, <c>self</c> : l'adresse du compte doit être celle de l'invitation). <c>Token</c> est le jeton complet du lien.</summary>
public sealed record AcceptInvitationCommand(string Token) : ICommand<Result<MembershipResponse>>;
