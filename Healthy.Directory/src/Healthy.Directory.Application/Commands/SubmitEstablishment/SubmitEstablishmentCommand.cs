using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.SubmitEstablishment;

/// <summary>Soumission de l'établissement actif à la vérification (<c>submitEstablishmentForVerification</c>, US-009).</summary>
public sealed record SubmitEstablishmentCommand(Guid EstablishmentId) : ICommand<Result<EstablishmentResponse>>;
