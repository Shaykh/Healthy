using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Commands.VerifyProfessional;

/// <summary>Valide un professionnel, ou lève sa suspension (<c>verifyProfessional</c>, POL-190).</summary>
public sealed record VerifyProfessionalCommand(Guid ProfessionalId) : ICommand<Result<ProfessionalResponse>>;
