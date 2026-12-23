using Healthy.Directory.Application.Abstractions;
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

namespace Healthy.Directory.Application.Commands.AddSite;

/// <summary>
/// Ajoute un site : la commune doit exister et être active dans le référentiel <c>communes</c> (et le quartier, s'il est donné, dans <c>neighbourhoods</c>).
/// Une commune avec un point de repère suffit, sans position (US-008 critère 2).
/// </summary>
public sealed class AddSiteCommandHandler(
    IEstablishmentRepository repository,
    IReferentialRepository referentials,
    IAccessGuard accessGuard,
    IOutboxWriter outbox,
    IUnitOfWork unitOfWork,
    ISearchProjector projector) : ICommandHandler<AddSiteCommand, Result<SiteResponse>>
{
    public async Task<Result<SiteResponse>> HandleAsync(AddSiteCommand command, CancellationToken cancellationToken)
    {
        var loaded = await EstablishmentScope.LoadActiveAsync(accessGuard.IsActiveEstablishment(command.EstablishmentId), repository, command.EstablishmentId, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<SiteResponse>(loaded.Error);

        var commune = await referentials.GetAsync(ReferentialKinds.Communes, command.CommuneCode, cancellationToken);
        if (commune is not { Active: true })
            return Result.Failure<SiteResponse>(DirectoryErrors.InvalidSite($"Unknown commune '{command.CommuneCode}'."));

        if (!string.IsNullOrWhiteSpace(command.NeighbourhoodCode))
        {
            var neighbourhood = await referentials.GetAsync(ReferentialKinds.Neighbourhoods, command.NeighbourhoodCode, cancellationToken);
            if (neighbourhood is not { Active: true } || neighbourhood.ParentCode != command.CommuneCode)
                return Result.Failure<SiteResponse>(DirectoryErrors.InvalidSite($"Unknown neighbourhood '{command.NeighbourhoodCode}' for the commune '{command.CommuneCode}'."));
        }

        var created = Site.Create(
            command.EstablishmentId, command.Name, command.CommuneCode, command.NeighbourhoodCode, command.AddressLine, command.Landmark,
            command.Latitude, command.Longitude, command.OpeningHoursJson);
        if (created.IsFailure)
            return Result.Failure<SiteResponse>(created.Error);

        await repository.AddSiteAsync(created.Value, cancellationToken);
        // Itération 15 (D4) : l'événement part par l'outbox, dans la transaction de l'ajout du site.
        await outbox.EnqueueAsync(
            "directory.site-changed",
            new SiteChangedIntegrationEvent { EstablishmentId = command.EstablishmentId, SiteId = created.Value.Id, Name = created.Value.Name, Active = true },
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await projector.RebuildEstablishmentAsync(command.EstablishmentId, cancellationToken);
        return Result.Success(created.Value.ToResponse());
    }
}
