namespace Healthy.Compliance.Infrastructure.Storage;

/// <summary>Configuration du stockage objet des justificatifs (section <c>DocumentStore</c>, D5).</summary>
public sealed class DocumentStoreOptions
{
    /// <summary>Nom de la section de configuration.</summary>
    public const string SectionName = "DocumentStore";

    /// <summary>Fournisseur : <c>S3</c> (MinIO ou S3) ou <c>Simulator</c> (mémoire, développement et tests).</summary>
    public string Provider { get; set; } = "S3";

    /// <summary>URL interne du service S3 (celle que l'API appelle, par exemple <c>http://minio:9000</c> en pile Docker).</summary>
    public string ServiceUrl { get; set; } = "http://localhost:9000";

    /// <summary>
    /// URL publique du service, utilisée pour signer les liens de lecture remis au navigateur (distincte de <see cref="ServiceUrl"/> en pile Docker) ;
    /// <see cref="ServiceUrl"/> si vide.
    /// </summary>
    public string? PublicEndpoint { get; set; }

    /// <summary>Identifiant d'accès.</summary>
    public string AccessKey { get; set; } = string.Empty;

    /// <summary>Secret d'accès.</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Nom du seau privé des justificatifs.</summary>
    public string BucketName { get; set; } = "healthy-verification-documents";

    /// <summary>Région de signature.</summary>
    public string Region { get; set; } = "us-east-1";

    /// <summary>
    /// Nom de la clé de chiffrement côté serveur (SSE-KMS) ; vide = pas d'en-tête de chiffrement (le stockage peut chiffrer par défaut).
    /// En développement : clé statique (<c>MINIO_KMS_SECRET_KEY</c>) en attendant OpenBao (itération 19).
    /// </summary>
    public string? ServerSideEncryptionKeyId { get; set; }

    /// <summary>Crée le seau au démarrage s'il n'existe pas.</summary>
    public bool CreateBucketOnStartup { get; set; } = true;
}
