using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.RebuildSearch;

/// <summary>
/// Reconstruction complète de la projection de recherche (<c>rebuild-search</c>, D3), lancée par l'exploitant en ligne de commande (<c>dotnet Healthy.Directory.Api.dll rebuild-search</c>,
/// voir <c>docs/RUNBOOKS.md</c>) : aucune route HTTP. Le résultat est le nombre d'établissements recalculés.
/// </summary>
/// <param name="Republish">Option <c>--republish</c> (REV-14-003) : après le recalcul, republie <c>directory.listing-changed</c> pour <b>chaque</b> cible, publiée ou connue non publiée,
/// même sans changement, afin de resynchroniser <c>directory_listings</c> de Patient. Sans l'option, seuls les changements sont publiés.</param>
public sealed record RebuildSearchCommand(bool Republish = false) : ICommand<Result<int>>;
