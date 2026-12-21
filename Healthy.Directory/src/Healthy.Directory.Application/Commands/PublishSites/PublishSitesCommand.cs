using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.PublishSites;

/// <summary>
/// Commande de rattrapage <c>publish-sites</c> (itération 15, D4), lancée par l'exploitant en ligne de commande (<c>dotnet Healthy.Directory.Api.dll publish-sites</c>, voir
/// <c>docs/RUNBOOKS.md</c>) : republie <c>directory.site-changed</c> une fois par site existant, pour alimenter la projection <c>sites</c> d'Appointment. Aucune route HTTP.
/// Le résultat est le nombre d'événements écrits dans l'outbox.
/// </summary>
public sealed record PublishSitesCommand : ICommand<Result<int>>;
