using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.Common;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.UpdateEstablishment;

/// <summary>ABAC <c>active-establishment</c> (404 hors portée), puis modification de l'établissement.</summary>
public sealed class UpdateEstablishmentCommandHandler(
    IEstablishmentRepository repository,
    IAccessGuard accessGuard,
    IUnitOfWork unitOfWork,
    ISearchProjector projector) : ICommandHandler<UpdateEstablishmentCommand, Result<EstablishmentResponse>>
{
    public async Task<Result<EstablishmentResponse>> HandleAsync(UpdateEstablishmentCommand command, CancellationToken cancellationToken)
    {
        var loaded = await EstablishmentScope.LoadActiveAsync(accessGuard.IsActiveEstablishment(command.EstablishmentId), repository, command.EstablishmentId, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<EstablishmentResponse>(loaded.Error);

        var establishment = loaded.Value;
        var updated = establishment.Update(command.Name, command.Kind, command.LegalId, command.Phone);
        if (updated.IsFailure)
            return Result.Failure<EstablishmentResponse>(updated.Error);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await projector.RebuildEstablishmentAsync(command.EstablishmentId, cancellationToken);
        return Result.Success(establishment.ToResponse(await EstablishmentScope.BlockersAsync(repository, establishment, cancellationToken)));
    }
}
