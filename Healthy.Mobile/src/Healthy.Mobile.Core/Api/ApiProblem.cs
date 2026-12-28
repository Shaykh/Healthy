using Healthy.Mobile.Core.Api.Generated.Models;
using Microsoft.Kiota.Abstractions.Serialization;

namespace Healthy.Mobile.Core.Api;

/// <summary>
/// Erreur renvoyée par la plateforme (problem+json, format C11 du contrat) : la décision se prend sur le <see cref="Code"/> stable
/// (<c>&lt;domaine&gt;.&lt;raison&gt;</c>), jamais sur le texte.
/// </summary>
public sealed record ApiProblem
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    /// <summary>Statut HTTP de la réponse.</summary>
    public int Status { get; init; }

    /// <summary>Code stable <c>&lt;domaine&gt;.&lt;raison&gt;</c> (par exemple <c>appointment.slot_unavailable</c>).</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Catégorie de l'erreur, si le serveur la fournit.</summary>
    public string? Category { get; init; }

    /// <summary>Titre court du problème (RFC 9457).</summary>
    public string? Title { get; init; }

    /// <summary>Détail lisible du problème, dans la langue du serveur ; à ne pas afficher tel quel (utiliser le code).</summary>
    public string? Detail { get; init; }

    /// <summary>Identifiant de corrélation à communiquer au support.</summary>
    public string? CorrelationId { get; init; }

    /// <summary>Erreurs de validation par champ.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; init; } = NoErrors;

    /// <summary>Champs de profil manquants (<c>appointment.profile_incomplete</c> seulement), dans le vocabulaire du contrat.</summary>
    public IReadOnlyList<string> MissingFields { get; init; } = [];

    /// <summary>Convertit le modèle <see cref="Problem"/> généré (levé par le client Kiota) en <see cref="ApiProblem"/>.</summary>
    public static ApiProblem From(Problem problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        var status = problem.Status ?? problem.ResponseStatusCode;
        var errors = new Dictionary<string, string[]>();
        if (problem.Errors is not null)
        {
            foreach (var (field, value) in problem.Errors.AdditionalData)
            {
                errors[field] = ToMessages(value);
            }
        }

        return new ApiProblem
        {
            Status = status,
            Code = problem.Code ?? ApiProblemReader.GenericCodeFor(status),
            Category = problem.Category,
            Title = problem.Title,
            Detail = problem.Detail,
            CorrelationId = problem.CorrelationId,
            Errors = errors,
            MissingFields = (problem.MissingFields ?? []).OfType<Problem_missingFields>().Select(Name).ToList(),
        };
    }

    /// <summary>Valeur du contrat d'un champ manquant (<c>DateOfBirth</c> donne <c>dateOfBirth</c>).</summary>
    private static string Name(Problem_missingFields field) => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(field.ToString());

    private static string[] ToMessages(object? value) => value switch
    {
        null => [],
        string text => [text],
        UntypedString untypedText => [untypedText.GetValue() ?? string.Empty],
        UntypedArray array => array.GetValue().SelectMany(item => ToMessages(item)).ToArray(),
        IEnumerable<object?> items => items.SelectMany(item => ToMessages(item)).ToArray(),
        _ => [value.ToString() ?? string.Empty],
    };
}
