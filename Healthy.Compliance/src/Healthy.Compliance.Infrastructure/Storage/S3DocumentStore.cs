using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Healthy.Compliance.Application.Ports;
using Microsoft.Extensions.Options;

namespace Healthy.Compliance.Infrastructure.Storage;

/// <summary>
/// Adaptateur S3 de <see cref="IDocumentStore"/> (AWSSDK.S3, compatible MinIO). Deux clients : l'un vers l'URL interne pour les écritures, l'autre
/// configuré sur l'URL publique pour <b>signer</b> les liens de lecture (la signature est locale, aucun appel réseau) : un lien émis avec l'hôte interne
/// serait illisible depuis le navigateur.
/// </summary>
public sealed class S3DocumentStore : IDocumentStore, IDisposable
{
    private readonly IAmazonS3 _client;
    private readonly IAmazonS3 _signingClient;
    private readonly DocumentStoreOptions _options;
    private readonly TimeProvider _clock;

    /// <summary>Crée l'adaptateur à partir de la configuration.</summary>
    public S3DocumentStore(IOptions<DocumentStoreOptions> options, TimeProvider clock)
    {
        _options = options.Value;
        _clock = clock;
        _client = CreateClient(_options, _options.ServiceUrl);
        _signingClient = CreateClient(_options, string.IsNullOrWhiteSpace(_options.PublicEndpoint) ? _options.ServiceUrl : _options.PublicEndpoint);
    }

    /// <summary>Crée un client S3 (adressage par chemin, signature v4) vers <paramref name="serviceUrl"/>.</summary>
    internal static IAmazonS3 CreateClient(DocumentStoreOptions options, string serviceUrl) =>
        new AmazonS3Client(
            new BasicAWSCredentials(options.AccessKey, options.SecretKey),
            new AmazonS3Config { ServiceURL = serviceUrl, ForcePathStyle = true, AuthenticationRegion = options.Region });

    /// <summary>Client vers l'URL interne (utilisé par l'initialiseur du seau).</summary>
    internal IAmazonS3 Client => _client;

    public async Task PutAsync(string objectKey, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        var request = new PutObjectRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false
        };
        if (!string.IsNullOrWhiteSpace(_options.ServerSideEncryptionKeyId))
        {
            request.ServerSideEncryptionMethod = ServerSideEncryptionMethod.AWSKMS;
            request.ServerSideEncryptionKeyManagementServiceKeyId = _options.ServerSideEncryptionKeyId;
        }

        await _client.PutObjectAsync(request, cancellationToken);
    }

    public async Task<DocumentReadLink> GetReadUrlAsync(string objectKey, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        var expiresAt = _clock.GetUtcNow().UtcDateTime.Add(lifetime);
        var publicUri = new Uri(string.IsNullOrWhiteSpace(_options.PublicEndpoint) ? _options.ServiceUrl : _options.PublicEndpoint);
        var url = await _signingClient.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            Verb = HttpVerb.GET,
            // Le SDK mesure la durée en secondes entières à partir de la seconde courante : l'échéance est alignée sur la seconde pour que le lien ne dépasse jamais sa durée.
            Expires = new DateTime(expiresAt.Ticks - (expiresAt.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc),
            Protocol = publicUri.Scheme == Uri.UriSchemeHttps ? Protocol.HTTPS : Protocol.HTTP
        });
        return new DocumentReadLink(url, expiresAt);
    }

    public async Task DeleteAsync(string objectKey, CancellationToken cancellationToken = default) =>
        await _client.DeleteObjectAsync(_options.BucketName, objectKey, cancellationToken);

    public void Dispose()
    {
        _client.Dispose();
        _signingClient.Dispose();
    }
}
