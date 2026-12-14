using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Domain.Accounts;

/// <summary>
/// Demande de suppression de compte (RG-007, D10) : historique des demandes d'un patient. Au plus une demande ouverte (ni annulée ni exécutée) par patient.
/// Sous RLS par <c>app.patient_id</c> (D6).
/// </summary>
public sealed class DeletionRequest : IPatientScoped
{
    /// <summary>Délai avant l'effet de la suppression (RG-007).</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromDays(30);

    /// <summary>Identifiant de la demande.</summary>
    public Guid Id { get; private set; }

    /// <summary>Patient concerné.</summary>
    public Guid PatientId { get; private set; }

    /// <summary>
    /// Identifiant Keycloak du compte au moment de la demande : l'anonymisation délie le patient de son compte, et la suppression du compte d'identité
    /// (consommateur de <c>patient.account-deleted</c>, rejouable) en a encore besoin. Identifiant opaque, effacé une fois le compte supprimé.
    /// </summary>
    public string? KeycloakUserId { get; private set; }

    /// <summary>Date (UTC) de la demande.</summary>
    public DateTime RequestedAt { get; private set; }

    /// <summary>Date (UTC) d'effet : <see cref="RequestedAt"/> + 30 jours.</summary>
    public DateTime EffectiveAt { get; private set; }

    /// <summary>Date (UTC) d'annulation par reconnexion, si la demande a été annulée.</summary>
    public DateTime? CancelledAt { get; private set; }

    /// <summary>Date (UTC) d'exécution (anonymisation), si la suppression a eu lieu.</summary>
    public DateTime? ExecutedAt { get; private set; }

    private DeletionRequest()
    {
    }

    /// <summary>Ouvre une demande à l'instant donné.</summary>
    public static DeletionRequest Open(Guid patientId, string? keycloakUserId, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        PatientId = patientId,
        KeycloakUserId = keycloakUserId,
        RequestedAt = now,
        EffectiveAt = now + Delay
    };

    /// <summary>Annule la demande (reconnexion avant l'échéance).</summary>
    public void Cancel(DateTime now) => CancelledAt = now;

    /// <summary>Efface l'identifiant du compte d'identité, une fois ce compte supprimé.</summary>
    public void ClearKeycloakUserId() => KeycloakUserId = null;

    /// <summary>Marque la demande exécutée.</summary>
    public void MarkExecuted(DateTime now) => ExecutedAt = now;
}
