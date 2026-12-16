namespace Healthy.Patient.Domain.Accounts;

/// <summary>Statut d'un compte patient (D6, D10). Seuls <see cref="Active"/> et <see cref="DeletionPending"/> sont exposés par le contrat.</summary>
public enum PatientStatus
{
    /// <summary>Compte actif.</summary>
    Active = 0,

    /// <summary>Suppression demandée, effective après 30 jours (RG-007) ; une reconnexion l'annule.</summary>
    DeletionPending = 1,

    /// <summary>Compte supprimé : données administratives anonymisées, compte d'identité supprimé.</summary>
    Deleted = 2
}

/// <summary>Valeurs de contrat du statut (<c>openapi.yaml</c> : <c>active</c>, <c>deletion_pending</c>).</summary>
public static class PatientStatusNames
{
    /// <summary>Convertit un statut en sa valeur de contrat (<c>deleted</c> pour un compte supprimé).</summary>
    public static string ToContract(this PatientStatus status) => status switch
    {
        PatientStatus.Active => "active",
        PatientStatus.DeletionPending => "deletion_pending",
        _ => "deleted"
    };
}
