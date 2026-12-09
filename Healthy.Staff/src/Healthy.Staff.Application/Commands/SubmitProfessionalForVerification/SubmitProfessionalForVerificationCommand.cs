using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Commands.SubmitProfessionalForVerification;

/// <summary>Soumet le profil du professionnel connecté à la vérification (<c>submitProfessionalForVerification</c>, POL-140, <c>self</c>).</summary>
public sealed record SubmitProfessionalForVerificationCommand : ICommand<Result<ProfessionalResponse>>;
