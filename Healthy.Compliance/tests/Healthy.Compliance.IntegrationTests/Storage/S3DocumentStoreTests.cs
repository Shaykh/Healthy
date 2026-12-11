using Amazon.S3;
using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Infrastructure.Storage;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Healthy.Compliance.IntegrationTests.Storage;

/// <summary>
/// Adaptateur S3 contre MinIO (<see cref="MinioFixture"/>) : dépôt, lien signé lisible, lien expiré refusé, suppression.
/// </summary>
[Trait("Category", "Integration")]
[Collection("Integration")]
public sealed class S3DocumentStoreTests(MinioFixture minio)
{
    private S3DocumentStore NewStore()
    {
        var options = new DocumentStoreOptions
        {
            Provider = "S3",
            ServiceUrl = minio.ServiceUrl,
            PublicEndpoint = minio.ServiceUrl,
            AccessKey = MinioFixture.AccessKey,
            SecretKey = MinioFixture.SecretKey,
            BucketName = MinioFixture.BucketName,
            CreateBucketOnStartup = true
        };
        return new S3DocumentStore(Options.Create(options), TimeProvider.System);
    }

    /// <summary>Un objet déposé se relit par son lien signé de 5 minutes ; supprimé, il n'est plus lisible.</summary>
    [Fact]
    public async Task Given_StoredObject_When_ReadThroughSignedLink_Then_ContentReturnedUntilDeleted()
    {
        using var store = NewStore();
        await EnsureBucketAsync();
        var key = $"documents/{Guid.NewGuid():N}";
        await using (var content = new MemoryStream([1, 2, 3, 4]))
            await store.PutAsync(key, content, "application/pdf");

        var link = await store.GetReadUrlAsync(key, IDocumentStore.ReadLinkLifetime);
        // Le SDK convertit l'échéance en secondes entières par seconde courante : la durée signée est de 300 s au plus, moins le temps écoulé depuis le calcul (démarrage à froid compris).
        var signedSeconds = int.Parse(System.Text.RegularExpressions.Regex.Match(link.Url, @"X-Amz-Expires=(\d+)").Groups[1].Value);
        signedSeconds.ShouldBeInRange(295, 300);
        link.ExpiresAt.ShouldBeGreaterThan(DateTime.UtcNow);

        using var http = new HttpClient();
        (await http.GetByteArrayAsync(link.Url)).ShouldBe([1, 2, 3, 4]);

        await store.DeleteAsync(key);
        (await http.GetAsync(link.Url)).IsSuccessStatusCode.ShouldBeFalse();
    }

    /// <summary>Un lien d'une seconde est refusé une fois expiré.</summary>
    [Fact]
    public async Task Given_ShortLivedLink_When_ReadAfterExpiry_Then_Refused()
    {
        using var store = NewStore();
        await EnsureBucketAsync();
        var key = $"documents/{Guid.NewGuid():N}";
        await using (var content = new MemoryStream([9]))
            await store.PutAsync(key, content, "image/png");

        var link = await store.GetReadUrlAsync(key, TimeSpan.FromSeconds(1));
        await Task.Delay(TimeSpan.FromSeconds(3));

        using var http = new HttpClient();
        (await http.GetAsync(link.Url)).IsSuccessStatusCode.ShouldBeFalse();
    }

    private async Task EnsureBucketAsync()
    {
        using var client = minio.CreateClient();
        try { await client.PutBucketAsync(MinioFixture.BucketName); }
        catch (AmazonS3Exception) { /* déjà créé par la fixture ou l'initialiseur */ }
    }
}
