using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;

namespace Healthy.Patient.Application.Commands.RemoveDependent;

/// <summary>Retire le lien de responsabilité de l'appelant sur une personne (<c>removeDependent</c>, POL-120, <c>self-or-guardian</c>) ; la personne n'est pas supprimée.</summary>
public sealed record RemoveDependentCommand(Guid DependentId) : ICommand<Result>;

/// <summary>Validateur de <see cref="RemoveDependentCommand"/>.</summary>
public sealed class RemoveDependentCommandValidator : AbstractValidator<RemoveDependentCommand>
{
    public RemoveDependentCommandValidator() => RuleFor(x => x.DependentId).NotEmpty();
}

/// <summary>
/// Refus <c>patient.last_legal_representative</c> si le retrait laisse un mineur sans représentant légal (RG-003, RG-004), un autre représentant légal en attente de suppression ne comptant pas (REV-13-007) ; sinon retire le lien et publie
/// <c>patient.dependent-removed</c>. Le retrait du lien d'un aidant n'est jamais bloqué.
/// </summary>
public sealed class RemoveDependentCommandHandler(
    IAccessGuard guard,
    DependentAccess access,
    IPatientAccountRepository accounts,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RemoveDependentCommand, Result>
{
    public async Task<Result> HandleAsync(RemoveDependentCommand command, CancellationToken cancellationToken)
    {
        var allowed = await guard.IsSelfOrGuardianAsync(command.DependentId, cancellationToken);
        if (allowed.IsFailure)
            return Result.Failure(allowed.Error);

        var resolved = await access.ResolveAsync(command.DependentId, requireLegalRepresentative: false, cancellationToken);
        if (resolved.IsFailure)
            return Result.Failure(resolved.Error);

        var (caller, dependent, link) = resolved.Value;
        var now = timeProvider.GetUtcNow().UtcDateTime;

        using (contextAccessor.Use(null, caller.Id))
        {
            if (link.LegalRepresentative && dependent.IsMinor(DateOnly.FromDateTime(now)))
            {
                var guardians = await accounts.GetGuardiansOfAsync(dependent.Id, cancellationToken);
                // Un autre représentant légal en attente de suppression ne compte pas : à son échéance le mineur serait sans responsable (REV-13-007, D10).
                var remaining = false;
                foreach (var other in guardians.Where(g => g.LegalRepresentative && g.GuardianPatientId != caller.Id))
                {
                    if (!await accounts.IsCoGuardianPendingDeletionAsync(other.GuardianPatientId, cancellationToken))
                    {
                        remaining = true;
                        break;
                    }
                }

                if (!remaining)
                    return Result.Failure(PatientErrors.LastLegalRepresentative);
            }

            accounts.RemoveDependency(link);
            await outboxWriter.EnqueueAsync(
                "patient.dependent-removed",
                new DependentRemovedIntegrationEvent { DependentPatientId = dependent.Id, GuardianPatientId = caller.Id, RemovedAt = now, OccurredOn = now },
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
