namespace Healthy.Compliance.Application.Ports;

/// <summary>Lien de lecture temporaire vers un objet stocké.</summary>
/// <param name="Url">Adresse signée, émise avec l'URL publique du stockage.</param>
/// <param name="ExpiresAt">Date (UTC) d'expiration du lien.</param>
public sealed record DocumentReadLink(string Url, DateTime ExpiresAt);

/// <summary>
/// Port du stockage objet des justificatifs (D5, DAT § 8) : adaptateur S3 (compatible MinIO) et simulateur en mémoire, choisis par
/// <c>DocumentStore:Provider</c> (<c>S3</c> ou <c>Simulator</c>).
/// </summary>
public interface IDocumentStore
{
    /// <summary>Durée de validité des liens de lecture : 5 minutes.</summary>
    public static readonly TimeSpan ReadLinkLifetime = TimeSpan.FromMinutes(5);

    /// <summary>Dépose un objet (chiffré côté serveur par le stockage) sous la clé donnée.</summary>
    /// <param name="objectKey">Clé aléatoire de l'objet.</param>
    /// <param name="content">Contenu, lu depuis sa position courante.</param>
    /// <param name="contentType">Type MIME reconnu par la signature.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task PutAsync(string objectKey, Stream content, string contentType, CancellationToken cancellationToken = default);

    /// <summary>Émet un lien de lecture signé valable <paramref name="lifetime"/>.</summary>
    /// <param name="objectKey">Clé de l'objet.</param>
    /// <param name="lifetime">Durée de validité.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task<DocumentReadLink> GetReadUrlAsync(string objectKey, TimeSpan lifetime, CancellationToken cancellationToken = default);

    /// <summary>Supprime un objet (sans erreur s'il n'existe pas).</summary>
    Task DeleteAsync(string objectKey, CancellationToken cancellationToken = default);
}
