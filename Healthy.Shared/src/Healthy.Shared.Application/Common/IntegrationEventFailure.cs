using Healthy.Shared.Domain.Common;

namespace Healthy.Shared.Application.Common;

/// <summary>
/// Classement, par <see cref="Error.Category"/>, des échecs d'un <see cref="Result"/> dans un handler d'événement d'intégration (D5, D9) :
/// <see cref="ErrorCategory.Duplicate"/> vaut succès (effet déjà présent), <see cref="ErrorCategory.Validation"/> est définitif (DLQ directe),
/// toute autre catégorie est transitoire (exception ordinaire : retry différé puis DLQ à l'épuisement). Le code de l'erreur n'est jamais lu.
/// </summary>
public static class IntegrationEventFailure
{
    /// <summary>Indique si l'erreur est un doublon (catégorie <see cref="ErrorCategory.Duplicate"/>, quel que soit son code), à traiter comme un succès.</summary>
    public static bool IsDuplicate(Error error) => error.Category == ErrorCategory.Duplicate;

    /// <summary>
    /// Construit l'exception à lever pour un échec qui n'est pas un doublon : <see cref="PermanentIntegrationEventException"/> pour
    /// la catégorie <see cref="ErrorCategory.Validation"/>, <see cref="InvalidOperationException"/> pour toute autre catégorie (<c>NotFound</c>, <c>Conflict</c>, <c>Internal</c>, …).
    /// </summary>
    /// <param name="error">Erreur du résultat en échec.</param>
    /// <param name="context">Description de l'opération en échec, reprise dans le message.</param>
    public static Exception ToException(Error error, string context)
    {
        var message = $"{context}: [{error.Code}] {error.Message}";
        return error.Category == ErrorCategory.Validation
            ? new PermanentIntegrationEventException(message)
            : new InvalidOperationException(message);
    }
}
