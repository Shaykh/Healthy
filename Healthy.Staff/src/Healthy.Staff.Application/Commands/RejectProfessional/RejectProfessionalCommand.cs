using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Commands.RejectProfessional;

/// <summary>Refuse un professionnel avec un motif obligatoire (<c>rejectProfessional</c>, POL-190, RG-014).</summary>
public sealed record RejectProfessionalCommand(Guid ProfessionalId, string? Reason) : ICommand<Result<ProfessionalResponse>>;
