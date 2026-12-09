using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.UpdateEstablishment;

/// <summary>Modification des informations de l'établissement actif (<c>updateEstablishment</c>).</summary>
public sealed record UpdateEstablishmentCommand(Guid EstablishmentId, string Name, string Kind, string? LegalId, string? Phone) : ICommand<Result<EstablishmentResponse>>;
