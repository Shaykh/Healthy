namespace Healthy.Shared.Domain.Common;

/// <summary>
/// Catégorie d'une <see cref="Error"/>. C'est elle, et jamais le code, qui commande les décisions (statut HTTP, traitement d'un doublon par un consommateur d'événements).
/// </summary>
public enum ErrorCategory
{
    /// <summary>Ressource introuvable (HTTP 404).</summary>
    NotFound,

    /// <summary>Données invalides (HTTP 400).</summary>
    Validation,

    /// <summary>Opération impossible dans l'état courant (HTTP 400).</summary>
    InvalidOperation,

    /// <summary>Conflit avec l'état courant (HTTP 409).</summary>
    Conflict,

    /// <summary>Doublon d'un effet métier déjà présent, clé d'idempotence (HTTP 409).</summary>
    Duplicate,

    /// <summary>Erreur interne ; le message d'origine ne sort jamais de l'API (HTTP 500).</summary>
    Internal,

    /// <summary>
    /// Accès refusé à un utilisateur authentifié (HTTP 403), par exemple un établissement dont il n'est pas membre. Ajoutée en dernier pour ne pas
    /// changer la valeur numérique des autres catégories.
    /// </summary>
    Forbidden,

    /// <summary>
    /// Appel sans authentification valide (HTTP 401) : jeton absent, expiré ou invalide. Ajoutée après <see cref="Forbidden"/> pour ne pas changer la valeur
    /// numérique des autres catégories.
    /// </summary>
    Unauthenticated
}
