using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.Mappings;

/// <summary>Conversions entre les agrégats de la plateforme et les réponses de l'API.</summary>
internal static class PlatformMappings
{
    public static ProfessionalResponse ToResponse(this Professional professional, IEnumerable<ProfessionalDocument> documents) => new(
        professional.Id,
        professional.FirstName,
        professional.LastName,
        professional.Profession,
        professional.SpecialtyCodes,
        professional.Status.ToCode(),
        professional.RejectionReason,
        professional.OrderNumber,
        professional.Gender,
        professional.Bio,
        documents.Select(d => new DocumentRefResponse(d.Id, d.Kind)).ToList());

    public static MembershipResponse ToResponse(this Membership membership, DateTime now) => new(
        membership.Id,
        membership.ProfessionalId,
        membership.EstablishmentId,
        membership.Roles,
        membership.EffectiveStatus(now).ToCode(),
        membership.Email,
        membership.ExpiresAt);

    public static MembershipResponse ToResponse(this MembershipLink link, string? email, DateTime now) => new(
        link.Id,
        link.ProfessionalId,
        link.LinkedEstablishmentId,
        link.Roles,
        link.EffectiveStatus(now).ToCode(),
        email,
        link.ExpiresAt);

    public static ActResponse ToResponse(this Act act) => new(act.Id, act.ProfessionalId, act.Label, act.DurationMinutes, act.FeeXof, act.DepositXof, act.CmuCovered);

    public static string DisplayName(this Professional professional) => $"{professional.FirstName} {professional.LastName}".Trim();
}
