using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;

namespace Healthy.Patient.Application.Commands.RequestAccountDeletion;

/// <summary>Demande la suppression du compte du patient connecté (<c>requestAccountDeletion</c>, POL-120, <c>self</c>, RG-007, D10).</summary>
public sealed record RequestAccountDeletionCommand : ICommand<Result<DeletionRequestResponse>>;

/// <summary>Validateur de <see cref="RequestAccountDeletionCommand"/> (aucun paramètre).</summary>
public sealed class RequestAccountDeletionCommandValidator : AbstractValidator<RequestAccountDeletionCommand>;

/// <summary>
/// Refus <c>patient.deletion_blocked_by_dependent</c> si le patient est le seul représentant légal d'une personne à charge (un autre représentant légal lui-même en attente de suppression ne compte pas, REV-13-007), et <c>patient.deletion_already_requested</c> si une demande est en cours.
/// Sinon : statut <c>deletion_pending</c>, effet à +30 jours, publication de <c>patient.deletion-requested</c> ; la révocation des sessions est faite par le consommateur de cet événement (rejouable).
/// </summary>
public sealed class RequestAccountDeletionCommandHandler(
    CurrentPatientResolver resolver,
    IPatientAccountRepository accounts,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RequestAccountDeletionCommand, Result<DeletionRequestResponse>>
{
    public async Task<Result<DeletionRequestResponse>> HandleAsync(RequestAccountDeletionCommand command, CancellationToken cancellationToken)
    {
        var patient = await resolver.ResolveAsync(cancellationToken);
        if (patient is null)
            return Result.Failure<DeletionRequestResponse>(PatientErrors.ProfileNotFound);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        using (contextAccessor.Use(null, patient.Id))
        {
            if (patient.Status != PatientStatus.Active)
                return Result.Failure<DeletionRequestResponse>(PatientErrors.DeletionAlreadyRequested);

            if (await accounts.IsSoleLegalRepresentativeOfAnyDependentAsync(patient.Id, cancellationToken))
                return Result.Failure<DeletionRequestResponse>(PatientErrors.DeletionBlockedByDependent);

            var requested = patient.RequestDeletion(now);
            if (requested.IsFailure)
                return Result.Failure<DeletionRequestResponse>(requested.Error);

            var request = DeletionRequest.Open(patient.Id, patient.KeycloakUserId, now);
            await accounts.AddDeletionRequestAsync(request, cancellationToken);
            await outboxWriter.EnqueueAsync(
                "patient.deletion-requested",
                new PatientDeletionRequestedIntegrationEvent { PatientId = patient.Id, RequestedAt = request.RequestedAt, EffectiveAt = request.EffectiveAt, OccurredOn = now },
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success(new DeletionRequestResponse(request.RequestedAt, request.EffectiveAt));
        }
    }
}
