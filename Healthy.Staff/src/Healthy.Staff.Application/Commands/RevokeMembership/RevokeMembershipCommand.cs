using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Application.Commands.RevokeMembership;

/// <summary>Retire un membre actif ou annule une invitation de l'établissement actif (<c>revokeMembership</c>, POL-111, RG-017).</summary>
public sealed record RevokeMembershipCommand(Guid MembershipId) : ICommand<Result>;
