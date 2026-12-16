namespace Healthy.Compliance.Domain;

/// <summary>Natures de consentement (contrat : <c>ConsentInput.kind</c>). Les deux premières sont celles de l'inscription (RG-009, D4) ; les autres sont réservées à la version 2.</summary>
public static class ConsentKinds
{
    /// <summary>Conditions d'utilisation.</summary>
    public const string TermsOfUse = "terms_of_use";

    /// <summary>Traitement des données personnelles.</summary>
    public const string DataProcessing = "data_processing";

    /// <summary>Traitement des données de santé (version 2).</summary>
    public const string HealthDataProcessing = "health_data_processing";

    /// <summary>Téléconsultation (version 2).</summary>
    public const string Teleconsultation = "teleconsultation";

    /// <summary>Partage du dossier (version 2).</summary>
    public const string RecordSharing = "record_sharing";

    /// <summary>Communications commerciales (version 2).</summary>
    public const string Marketing = "marketing";

    /// <summary>Consentements requis pour dépasser la recherche (RG-009).</summary>
    public static readonly IReadOnlyList<string> Required = [TermsOfUse, DataProcessing];

    private static readonly HashSet<string> Known = [TermsOfUse, DataProcessing, HealthDataProcessing, Teleconsultation, RecordSharing, Marketing];

    /// <summary>Indique si <paramref name="kind"/> est une nature connue.</summary>
    public static bool IsKnown(string? kind) => kind is not null && Known.Contains(kind);
}
