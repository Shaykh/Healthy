using Healthy.Directory.Application.Common;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Directory;

namespace Healthy.Directory.Application.Commands.UpsertReferential;

/// <summary>
/// Crée ou met à jour une entrée de référentiel. Un quartier exige une commune parente existante. Publie <c>directory.referential-changed</c>
/// (Staff valide codes de spécialité et professions, D15) et l'action <c>upsert-referential</c> du journal d'audit (D14).
/// </summary>
public sealed class UpsertReferentialCommandHandler(
    IReferentialRepository repository,
    ICurrentUser user,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpsertReferentialCommand, Result<ReferentialItemResponse>>
{
    public async Task<Result<ReferentialItemResponse>> HandleAsync(UpsertReferentialCommand command, CancellationToken cancellationToken)
    {
        if (!ReferentialKinds.All.Contains(command.Kind))
            return Result.Failure<ReferentialItemResponse>(DirectoryErrors.UnknownReferentialKind(command.Kind));

        var hasParent = !string.IsNullOrWhiteSpace(command.ParentCode);
        if (command.Kind == ReferentialKinds.Neighbourhoods)
        {
            if (!hasParent || await repository.GetAsync(ReferentialKinds.Communes, command.ParentCode!.Trim(), cancellationToken) is null)
                return Result.Failure<ReferentialItemResponse>(DirectoryErrors.InvalidReferentialItem("A neighbourhood needs an existing parent commune."));
        }
        else if (hasParent)
        {
            return Result.Failure<ReferentialItemResponse>(DirectoryErrors.InvalidReferentialItem("Only a neighbourhood has a parent code."));
        }

        var entry = await repository.GetAsync(command.Kind, command.Code.Trim(), cancellationToken);
        if (entry is null)
        {
            var created = ReferentialEntry.Create(command.Kind, command.Code, command.Label, command.ParentCode, command.Active, command.RequiresOrderRegistration);
            if (created.IsFailure)
                return Result.Failure<ReferentialItemResponse>(created.Error);

            entry = created.Value;
            await repository.AddAsync(entry, cancellationToken);
        }
        else
        {
            var updated = entry.Update(command.Label, command.ParentCode, command.Active, command.RequiresOrderRegistration);
            if (updated.IsFailure)
                return Result.Failure<ReferentialItemResponse>(updated.Error);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        await outboxWriter.EnqueueAsync(
            "directory.referential-changed",
            new ReferentialChangedIntegrationEvent
            {
                Kind = entry.Kind,
                Code = entry.Code,
                Label = entry.Label,
                ParentCode = entry.ParentCode,
                Active = entry.Active,
                RequiresOrderRegistration = entry.RequiresOrderRegistration,
                OccurredOn = now
            },
            cancellationToken);
        await outboxWriter.EnqueueAsync(
            AdminAuditEvents.RoutingKey,
            AdminAuditEvents.Create(user, "upsert-referential", "referential", $"{entry.Kind}/{entry.Code}", null, now),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entry.ToResponse());
    }
}
