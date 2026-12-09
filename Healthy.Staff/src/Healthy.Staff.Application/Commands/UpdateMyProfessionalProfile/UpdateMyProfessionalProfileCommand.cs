using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Commands.UpdateMyProfessionalProfile;

/// <summary>Crée ou modifie le profil du professionnel connecté (<c>updateMyProfessionalProfile</c>, POL-140, <c>self</c> : clé <c>sub</c> du jeton).</summary>
public sealed record UpdateMyProfessionalProfileCommand(
    string FirstName,
    string LastName,
    string? Gender,
    string Profession,
    IReadOnlyList<string> SpecialtyCodes,
    string? OrderNumber,
    string? Bio) : ICommand<Result<ProfessionalResponse>>;
