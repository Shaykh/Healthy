using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Healthy.Compliance.Application.Commands.GrantConsent;

/// <summary>
/// Accorde un consentement (D4, RG-009). Droits (POL-120, <c>self-or-guardian</c>) : pour soi, ou pour une personne à charge dont l'appelant est
/// <b>représentant légal</b> ; un aidant est refusé en <c>403</c> (<c>compliance.consent_requires_legal_representative</c>, RG-004), une personne hors portée en <c>404</c>.
/// Seule la version en vigueur est acceptée. Un consentement déjà actif pour la même version est renvoyé tel quel (aucun événement) ; un consentement actif d'une
/// autre version (périmée) est retiré puis remplacé.
/// </summary>
public sealed class GrantConsentCommandHandler(
    IAccessGuard guard,
    ICurrentUser user,
    IGuardianshipReader guardianships,
    IConsentRepository repository,
    IConsentCatalog catalog,
    TimeProvider timeProvider,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork,
    ILogger<GrantConsentCommandHandler> logger)
    : ICommandHandler<GrantConsentCommand, Result<ConsentResponse>>
{
    public async Task<Result<ConsentResponse>> HandleAsync(GrantConsentCommand command, CancellationToken cancellationToken)
    {
        var callerId = user.PatientId;
        var targetId = command.PatientId ?? callerId;
        if (callerId is null || targetId is null)
            return Result.Failure<ConsentResponse>(AccessGuardErrors.OutOfScope);

        var scope = await guard.IsSelfOrGuardianAsync(targetId.Value, cancellationToken);
        if (scope.IsFailure)
            return Result.Failure<ConsentResponse>(scope.Error);
        if (targetId != callerId && !await guardianships.IsLegalRepresentativeAsync(callerId.Value, targetId.Value, cancellationToken))
            return Result.Failure<ConsentResponse>(ComplianceErrors.ConsentRequiresLegalRepresentative);

        if (catalog.VersionOf(command.Kind) != command.Version)
            return Result.Failure<ConsentResponse>(ComplianceErrors.UnknownConsentVersion);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var active = await repository.GetActiveAsync(targetId.Value, command.Kind, cancellationToken);
        if (active is not null && active.Version == command.Version)
            return Result.Success(ConsentResponse.From(active));

        var granted = Consent.Grant(targetId.Value, command.Kind, command.Version, callerId.Value, now);
        if (granted.IsFailure)
            return Result.Failure<ConsentResponse>(granted.Error);
        var consent = granted.Value;

        var changed = new List<Consent>();
        if (active is not null && active.Revoke(now))
            changed.Add(active);
        await repository.AddAsync(consent, cancellationToken);
        changed.Add(consent);

        foreach (var aggregate in changed)
        {
            await eventDispatcher.DispatchAsync(aggregate.DomainEvents, cancellationToken);
            aggregate.ClearDomainEvents();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Consent granted: ConsentId={ConsentId}, Kind={Kind}, Version={Version}", consent.Id, consent.Kind, consent.Version);
        return Result.Success(ConsentResponse.From(consent));
    }
}
