using Healthy.Directory.Application.Abstractions;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.RebuildSearch;

/// <summary>
/// Reconstruit <c>search_entries</c> depuis l'état des projections (idempotent : une seconde exécution ne change rien). Le recalcul est le même que celui des événements,
/// établissement par établissement ; les lignes des établissements disparus sont retirées. Avec <c>Republish</c>, republie ensuite la fiche de chaque cible (REV-14-003).
/// </summary>
public sealed class RebuildSearchCommandHandler(ISearchProjector projector) : ICommandHandler<RebuildSearchCommand, Result<int>>
{
    public async Task<Result<int>> HandleAsync(RebuildSearchCommand command, CancellationToken cancellationToken)
    {
        var rebuilt = await projector.RebuildAllAsync(cancellationToken);
        if (command.Republish)
            await projector.RepublishListingsAsync(cancellationToken);

        return Result.Success(rebuilt);
    }
}
