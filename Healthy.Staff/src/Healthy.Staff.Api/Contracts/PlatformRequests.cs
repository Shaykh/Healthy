namespace Healthy.Staff.Api.Contracts;

/// <summary>Corps de <c>updateMyProfessionalProfile</c> (<c>ProfessionalProfileInput</c> du contrat).</summary>
public sealed record ProfessionalProfileRequest(
    string? FirstName,
    string? LastName,
    string? Gender,
    string? Profession,
    IReadOnlyList<string>? SpecialtyCodes,
    string? OrderNumber,
    string? Bio);

/// <summary>Corps de <c>rejectProfessional</c> (<c>RejectionInput</c> du contrat).</summary>
public sealed record RejectionRequest(string? Reason);

/// <summary>Corps de <c>suspendProfessional</c> (<c>SuspensionInput</c> du contrat).</summary>
public sealed record SuspensionRequest(string? Reason, DateTime? Until, bool CancelUpcomingAppointments);

/// <summary>Corps de <c>inviteMember</c> (<c>MembershipInput</c> du contrat).</summary>
public sealed record MembershipRequest(string? ProfessionalEmail, IReadOnlyList<string>? Roles);

/// <summary>Corps de <c>updateMemberRoles</c> (<c>MembershipRolesInput</c> du contrat).</summary>
public sealed record MembershipRolesRequest(IReadOnlyList<string>? Roles);

/// <summary>Corps de <c>createAct</c> et <c>updateAct</c> (<c>ActInput</c> du contrat).</summary>
public sealed record ActRequest(Guid ProfessionalId, string? Label, int DurationMinutes, int FeeXof, int DepositXof, bool CmuCovered, bool OnlineBooking);
