using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.CreateEstablishment;

/// <summary>Création d'un établissement en brouillon (<c>createEstablishment</c>, US-008).</summary>
public sealed record CreateEstablishmentCommand(string Name, string Kind, string? LegalId, string? Phone) : ICommand<Result<EstablishmentResponse>>;
