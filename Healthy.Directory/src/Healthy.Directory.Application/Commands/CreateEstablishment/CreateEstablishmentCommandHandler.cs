using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Directory;

namespace Healthy.Directory.Application.Commands.CreateEstablishment;

/// <summary>
/// Crée l'établissement en brouillon, ses paramètres par défaut (D11) et publie <c>directory.establishment-created</c> (D9) dans la même transaction.
/// L'établissement n'existe pas encore : le contexte d'établissement est celui de l'identifiant qui vient d'être généré (la RLS l'exige à l'écriture).
/// </summary>
public sealed class CreateEstablishmentCommandHandler(
    IEstablishmentRepository repository,
    ICurrentUser user,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateEstablishmentCommand, Result<EstablishmentResponse>>
{
    public async Task<Result<EstablishmentResponse>> HandleAsync(CreateEstablishmentCommand command, CancellationToken cancellationToken)
    {
        if (!user.IsAuthenticated || user.Subject is null)
            return Result.Failure<EstablishmentResponse>(Error.Unauthenticated("An authenticated professional is required."));

        var created = Establishment.Create(command.Name, command.Kind, command.LegalId, command.Phone, user.Subject);
        if (created.IsFailure)
            return Result.Failure<EstablishmentResponse>(created.Error);

        var establishment = created.Value;
        var now = timeProvider.GetUtcNow().UtcDateTime;

        using (contextAccessor.Use(establishment.Id))
        {
            await repository.AddAsync(establishment, cancellationToken);
            await repository.AddSettingsAsync(EstablishmentSettings.CreateDefault(establishment.Id, now), cancellationToken);
            await outboxWriter.EnqueueAsync(
                "directory.establishment-created",
                new EstablishmentCreatedIntegrationEvent
                {
                    EstablishmentId = establishment.Id,
                    Kind = establishment.Kind,
                    CreatedByKeycloakUserId = user.Subject,
                    OccurredOn = now
                },
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(establishment.ToResponse([]));
    }
}
