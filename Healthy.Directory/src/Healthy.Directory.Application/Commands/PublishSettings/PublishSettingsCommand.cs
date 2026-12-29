using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.PublishSettings;

/// <summary>
/// Commande de rattrapage <c>publish-settings</c> (itération 17, D5), lancée par l'exploitant en ligne de commande (<c>dotnet Healthy.Directory.Api.dll publish-settings</c>) : republie
/// <c>directory.establishment-settings-changed</c> avec la version en vigueur de chaque établissement, pour alimenter le pourcentage d'acompte dans la projection d'Appointment. Aucune route HTTP.
/// Le résultat est le nombre d'événements écrits dans l'outbox.
/// </summary>
public sealed record PublishSettingsCommand : ICommand<Result<int>>;
