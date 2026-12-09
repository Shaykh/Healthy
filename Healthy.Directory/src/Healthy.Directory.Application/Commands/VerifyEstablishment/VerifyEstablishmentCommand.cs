using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.VerifyEstablishment;

/// <summary>Validation d'un établissement par le back-office, ou levée de sa suspension (<c>verifyEstablishment</c>, POL-190).</summary>
public sealed record VerifyEstablishmentCommand(Guid EstablishmentId) : ICommand<Result<EstablishmentResponse>>;
