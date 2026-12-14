using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Healthy.Compliance.Application.Commands.RevokeConsent;

/// <summary>
/// Retire un consentement (US-005) : la ligne est conservée avec sa date de retrait. Droits (POL-120, <c>self-or-guardian</c>) : le patient pour lui-même, ou le
/// <b>représentant légal</b> d'une personne à charge (un aidant : <c>403</c>) ; un consentement absent ou hors portée : <c>404</c>. Retirer un consentement déjà
/// retiré renvoie la ligne sans nouvel événement.
/// </summary>
public sealed class RevokeConsentCommandHandler(
    IAccessGuard guard,
    ICurrentUser user,
    IGuardianshipReader guardianships,
    IConsentRepository repository,
    TimeProvider timeProvider,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork,
    ILogger<RevokeConsentCommandHandler> logger)
    : ICommandHandler<RevokeConsentCommand, Result<ConsentResponse>>
{
    public async Task<Result<ConsentResponse>> HandleAsync(RevokeConsentCommand command, CancellationToken cancellationToken)
    {
        var found = await repository.GetByIdAsync(command.ConsentId, cancellationToken);
        if (found.IsFailure)
            return Result.Failure<ConsentResponse>(AccessGuardErrors.OutOfScope);
        var consent = found.Value;

        var scope = await guard.IsSelfOrGuardianAsync(consent.PatientId, cancellationToken);
        if (scope.IsFailure)
            return Result.Failure<ConsentResponse>(scope.Error);
        if (user.PatientId != consent.PatientId
            && !await guardianships.IsLegalRepresentativeAsync(user.PatientId ?? Guid.Empty, consent.PatientId, cancellationToken))
            return Result.Failure<ConsentResponse>(ComplianceErrors.ConsentRequiresLegalRepresentative);

        if (consent.Revoke(timeProvider.GetUtcNow().UtcDateTime))
        {
            await eventDispatcher.DispatchAsync(consent.DomainEvents, cancellationToken);
            consent.ClearDomainEvents();
            await unitOfWork.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Consent revoked: ConsentId={ConsentId}, Kind={Kind}", consent.Id, consent.Kind);
        }

        return Result.Success(ConsentResponse.From(consent));
    }
}
