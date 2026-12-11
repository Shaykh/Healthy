using System.Text;

namespace Healthy.Shared.Domain.Common;

/// <summary>
/// Erreur de domaine : un code stable (<c>&lt;domaine&gt;.&lt;raison&gt;</c>, exposé aux clients qui s'en servent pour traduire), un message et une
/// <see cref="ErrorCategory"/> qui commande les décisions. Toute décision prise sur une erreur lit <see cref="Category"/>, jamais <see cref="Code"/>.
/// </summary>
public sealed record Error(string Code, string Message, ErrorCategory Category)
{
    /// <summary>Code stable générique de la catégorie <see cref="ErrorCategory.Internal"/>.</summary>
    public const string InternalCode = "common.internal";

    /// <summary>
    /// Absence d'erreur, portée par les résultats en succès. La catégorie n'a pas de sens ici ; <see cref="ErrorCategory.Internal"/> est prise
    /// pour qu'une erreur nulle, traduite par erreur, ne passe jamais pour un succès.
    /// </summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorCategory.Internal);

    private static readonly IReadOnlyDictionary<string, object?> NoExtensions = new Dictionary<string, object?>();

    /// <summary>
    /// Données structurées ajoutées en extensions du problem+json (par exemple les codes des pièces manquantes), pour que le client
    /// les traduise au lieu d'afficher <see cref="Message"/>. Jamais de donnée de santé ; ignorées pour la catégorie <see cref="ErrorCategory.Internal"/>.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Extensions { get; init; } = NoExtensions;

    /// <summary>Retourne une copie de l'erreur portant en plus l'extension <paramref name="name"/> (nom en camelCase).</summary>
    public Error WithExtension(string name, object? value) =>
        this with { Extensions = new Dictionary<string, object?>(Extensions) { [name] = value } };

    /// <summary>Crée une erreur <c>NotFound</c> : l'entité <paramref name="entity"/> d'identifiant <paramref name="id"/> est introuvable. Code : <c>&lt;entité en snake_case&gt;.not_found</c>.</summary>
    public static Error NotFound(string entity, object id) =>
        new($"{ToSnakeCase(entity)}.not_found", $"{entity} with ID {id} was not found.", ErrorCategory.NotFound);

    /// <summary>Crée une erreur <c>NotFound</c> de code explicite <paramref name="code"/> (<c>&lt;domaine&gt;.&lt;raison&gt;</c>).</summary>
    public static Error NotFound(string code, string entity, object id) =>
        new(code, $"{entity} with ID {id} was not found.", ErrorCategory.NotFound);

    /// <summary>Crée une erreur <c>Conflict</c> (conflit avec l'état courant), mappée en HTTP 409. Code : <c>common.conflict</c>.</summary>
    public static Error Conflict(string message) =>
        new("common.conflict", message, ErrorCategory.Conflict);

    /// <summary>Crée une erreur <c>Conflict</c> de code explicite <paramref name="code"/>.</summary>
    public static Error Conflict(string code, string message) =>
        new(code, message, ErrorCategory.Conflict);

    /// <summary>
    /// Doublon d'un effet métier déjà présent (clé d'idempotence). Réservé au pré-contrôle par clé métier positif et à la violation
    /// d'unicité sur un index d'idempotence ; un <see cref="Conflict(string)"/> n'est pas toujours un doublon. Mappé en HTTP 409 comme <see cref="Conflict(string)"/>.
    /// Code : <c>common.duplicate</c>.
    /// </summary>
    public static Error Duplicate(string message) =>
        new("common.duplicate", message, ErrorCategory.Duplicate);

    /// <summary>Crée un doublon de code explicite <paramref name="code"/>.</summary>
    public static Error Duplicate(string code, string message) =>
        new(code, message, ErrorCategory.Duplicate);

    /// <summary>Crée une erreur <c>Validation</c> (données invalides), mappée en HTTP 400. Code : <c>common.validation</c>.</summary>
    public static Error Validation(string message) =>
        new("common.validation", message, ErrorCategory.Validation);

    /// <summary>Crée une erreur <c>Validation</c> de code explicite <paramref name="code"/>.</summary>
    public static Error Validation(string code, string message) =>
        new(code, message, ErrorCategory.Validation);

    /// <summary>Crée une erreur <c>InvalidOperation</c> (opération impossible dans l'état courant), mappée en HTTP 400. Code : <c>common.invalid_operation</c>.</summary>
    public static Error InvalidOperation(string message) =>
        new("common.invalid_operation", message, ErrorCategory.InvalidOperation);

    /// <summary>Crée une erreur <c>InvalidOperation</c> de code explicite <paramref name="code"/>.</summary>
    public static Error InvalidOperation(string code, string message) =>
        new(code, message, ErrorCategory.InvalidOperation);

    /// <summary>Crée une erreur <c>Forbidden</c> (accès refusé à un utilisateur authentifié), mappée en HTTP 403. Code : <c>common.forbidden</c>.</summary>
    public static Error Forbidden(string message) =>
        new("common.forbidden", message, ErrorCategory.Forbidden);

    /// <summary>Crée une erreur <c>Forbidden</c> de code explicite <paramref name="code"/>.</summary>
    public static Error Forbidden(string code, string message) =>
        new(code, message, ErrorCategory.Forbidden);

    /// <summary>Crée une erreur <c>Unauthenticated</c> (appel sans authentification valide), mappée en HTTP 401. Code : <c>common.unauthenticated</c>.</summary>
    public static Error Unauthenticated(string message) =>
        new("common.unauthenticated", message, ErrorCategory.Unauthenticated);

    /// <summary>Crée une erreur <c>Unauthenticated</c> de code explicite <paramref name="code"/>.</summary>
    public static Error Unauthenticated(string code, string message) =>
        new(code, message, ErrorCategory.Unauthenticated);

    /// <summary>
    /// Crée une erreur interne (HTTP 500). Le <paramref name="message"/> sert à la journalisation : l'API ne le renvoie jamais au client.
    /// Code : <c>common.internal</c>.
    /// </summary>
    public static Error Internal(string message) =>
        new(InternalCode, message, ErrorCategory.Internal);

    /// <summary>Crée une erreur interne de code explicite <paramref name="code"/>.</summary>
    public static Error Internal(string code, string message) =>
        new(code, message, ErrorCategory.Internal);

    /// <summary>Convertit un message en erreur interne (<c>common.internal</c>).</summary>
    public static implicit operator Error(string message) =>
        Internal(message);

    /// <summary>Met un nom d'entité en snake_case (<c>MedicalRecord</c> → <c>medical_record</c>).</summary>
    private static string ToSnakeCase(string value)
    {
        var builder = new StringBuilder(value.Length + 4);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsUpper(c))
            {
                var startsWord = i > 0
                    && (char.IsLower(value[i - 1]) || char.IsDigit(value[i - 1])
                        || (char.IsUpper(value[i - 1]) && i + 1 < value.Length && char.IsLower(value[i + 1])));
                if (startsWord)
                    builder.Append('_');
                builder.Append(char.ToLowerInvariant(c));
            }
            else if (c is ' ' or '-')
            {
                builder.Append('_');
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}
