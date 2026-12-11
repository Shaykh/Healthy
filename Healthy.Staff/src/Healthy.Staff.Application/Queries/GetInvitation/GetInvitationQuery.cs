using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Queries.GetInvitation;

/// <summary>Consulte une invitation par son jeton complet (<c>getInvitation</c>, POL-140, <c>self</c> : l'adresse du compte doit être celle de l'invitation).</summary>
public sealed record GetInvitationQuery(string Token) : IQuery<Result<MembershipResponse>>;
