using Healthy.Shared.Domain.Common;

namespace Healthy.Shared.Application.Common;

/// <summary>
/// Classement, par <see cref="Error.Code"/>, des échecs d'un <see cref="Result"/> dans un gestionnaire d'événement d'intégration (D5, D9) :
/// <c>Duplicate</c> vaut succès (effet déjà présent), <c>Validation</c> est définitif (DLQ directe), tout autre code est transitoire
/// (exception ordinaire : retry différé puis DLQ à l'épuisement).
/// </summary>
public static class IntegrationEventFailure
{
    /// <summary>Code d'erreur d'un doublon (voir <see cref="Error.Duplicate"/>).</summary>
    public const string DuplicateCode = "Duplicate";

    /// <summary>Code d'erreur de validation (voir <see cref="Error.Validation"/>).</summary>
    public const string ValidationCode = "Validation";

    /// <summary>Indique si l'erreur est un doublon, à traiter comme un succès.</summary>
    public static bool IsDuplicate(Error error) => error.Code == DuplicateCode;

    /// <summary>
    /// Construit l'exception à lever pour un échec qui n'est pas un doublon : <see cref="PermanentIntegrationEventException"/> pour
    /// <c>Validation</c>, <see cref="InvalidOperationException"/> pour tout autre code (<c>NotFound</c>, <c>Conflict</c>, <c>Internal</c>, …).
    /// </summary>
    /// <param name="error">Erreur du résultat en échec.</param>
    /// <param name="context">Description de l'opération en échec, reprise dans le message.</param>
    public static Exception ToException(Error error, string context)
    {
        var message = $"{context}: [{error.Code}] {error.Message}";
        return error.Code == ValidationCode
            ? new PermanentIntegrationEventException(message)
            : new InvalidOperationException(message);
    }
}
