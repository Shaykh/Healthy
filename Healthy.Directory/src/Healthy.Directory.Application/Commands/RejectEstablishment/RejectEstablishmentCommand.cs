using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.RejectEstablishment;

/// <summary>Refus motivé d'un établissement par le back-office (<c>rejectEstablishment</c>, RG-014, POL-190).</summary>
public sealed record RejectEstablishmentCommand(Guid EstablishmentId, string? Reason) : ICommand<Result<EstablishmentResponse>>;
