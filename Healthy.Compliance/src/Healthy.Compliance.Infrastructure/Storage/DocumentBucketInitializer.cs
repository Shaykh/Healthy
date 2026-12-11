using Amazon.S3;
using Amazon.S3.Util;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Compliance.Infrastructure.Storage;

/// <summary>
/// Crée au démarrage le seau privé des justificatifs s'il n'existe pas (D5). Le seau est privé par défaut (aucune politique d'accès public).
/// Un stockage encore indisponible est réessayé quelques fois puis journalisé : l'API démarre quand même (les dépôts échoueront jusqu'à son retour).
/// </summary>
public sealed class DocumentBucketInitializer(S3DocumentStore store, IOptions<DocumentStoreOptions> options, ILogger<DocumentBucketInitializer> logger) : IHostedService
{
    private const int Attempts = 10;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.CreateBucketOnStartup)
            return;

        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            try
            {
                if (!await AmazonS3Util.DoesS3BucketExistV2Async(store.Client, settings.BucketName))
                {
                    await store.Client.PutBucketAsync(settings.BucketName, cancellationToken);
                    logger.LogInformation("Created the private bucket {Bucket}", settings.BucketName);
                }

                return;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Object storage not ready (attempt {Attempt}/{Attempts})", attempt, Attempts);
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        }

        logger.LogError("Could not ensure the bucket {Bucket} after {Attempts} attempts", settings.BucketName, Attempts);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
