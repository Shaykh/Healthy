using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;

namespace Healthy.Patient.Application.Commands.CancelPendingAccountDeletion;

/// <summary>
/// Annule la demande de suppression du patient connecté s'il se reconnecte (RG-007, D10). <paramref name="TokenIssuedAt"/> est la date d'émission (<c>iat</c>) du jeton : seul un jeton
/// émis <b>après</b> la demande (donc après la révocation des sessions) prouve une reconnexion ; un jeton antérieur, encore valable jusqu'à son expiration, ne l'annule pas.
/// Commande interne, déclenchée par le middleware de l'API Patient ; sans route propre.
/// </summary>
public sealed record CancelPendingAccountDeletionCommand(DateTimeOffset? TokenIssuedAt) : ICommand<Result<bool>>;

/// <summary>Validateur de <see cref="CancelPendingAccountDeletionCommand"/>.</summary>
public sealed class CancelPendingAccountDeletionCommandValidator : AbstractValidator<CancelPendingAccountDeletionCommand>;

/// <summary>Renvoie <see langword="true"/> quand une demande a été annulée ; publie alors <c>patient.deletion-cancelled</c>.</summary>
public sealed class CancelPendingAccountDeletionCommandHandler(
    CurrentPatientResolver resolver,
    IPatientAccountRepository accounts,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CancelPendingAccountDeletionCommand, Result<bool>>
{
    public async Task<Result<bool>> HandleAsync(CancelPendingAccountDeletionCommand command, CancellationToken cancellationToken)
    {
        var patient = await resolver.ResolveAsync(cancellationToken);
        if (patient is null || patient.Status != PatientStatus.DeletionPending || patient.DeletionRequestedAt is not { } requestedAt)
            return Result.Success(false);

        if (command.TokenIssuedAt is not { } issuedAt || !IsAfter(issuedAt.UtcDateTime, requestedAt))
            return Result.Success(false);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        using (contextAccessor.Use(null, patient.Id))
        {
            patient.CancelDeletion(now);
            (await accounts.FindOpenDeletionRequestAsync(patient.Id, cancellationToken))?.Cancel(now);
            await outboxWriter.EnqueueAsync(
                "patient.deletion-cancelled",
                new PatientDeletionCancelledIntegrationEvent { PatientId = patient.Id, CancelledAt = now, OccurredOn = now },
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(true);
    }

    /// <summary>Compare à la seconde (le <c>iat</c> d'un jeton n'a pas de fraction) : un jeton émis dans la seconde de la demande est antérieur à la révocation.</summary>
    private static bool IsAfter(DateTime issuedAt, DateTime requestedAt) =>
        TruncateToSecond(issuedAt) > TruncateToSecond(requestedAt);

    private static DateTime TruncateToSecond(DateTime value) => new(value.Ticks - (value.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
}
