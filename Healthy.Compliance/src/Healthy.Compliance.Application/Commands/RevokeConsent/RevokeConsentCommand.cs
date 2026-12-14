using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Commands.RevokeConsent;

/// <summary>Commande de retrait d'un consentement (<c>revokeConsent</c>).</summary>
/// <param name="ConsentId">Consentement à retirer.</param>
public sealed record RevokeConsentCommand(Guid ConsentId) : ICommand<Result<ConsentResponse>>;
