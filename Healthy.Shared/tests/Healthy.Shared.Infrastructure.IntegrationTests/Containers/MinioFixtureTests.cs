using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Containers;

/// <summary>CT-12 (D5) : le seau des justificatifs est privé, un lien signé le rend lisible, puis le lien expire.</summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class MinioFixtureTests(MinioFixture minio)
{
    private static readonly HttpClient Http = new();

    [Fact]
    public async Task Given_PrivateBucket_When_ReadingAnObjectWithoutSignature_Then_AccessIsDenied()
    {
        using var client = minio.CreateClient();
        var key = $"anonymous-{Guid.NewGuid():N}";
        await client.PutObjectAsync(new PutObjectRequest { BucketName = MinioFixture.BucketName, Key = key, ContentBody = "secret" });

        var response = await Http.GetAsync($"{minio.ServiceUrl}/{MinioFixture.BucketName}/{key}");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_SignedLink_When_ReadingBeforeAndAfterExpiry_Then_ReadableThenRefused()
    {
        using var client = minio.CreateClient();
        var key = $"signed-{Guid.NewGuid():N}";
        await client.PutObjectAsync(new PutObjectRequest { BucketName = MinioFixture.BucketName, Key = key, ContentBody = "justificatif" });

        var url = await client.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = MinioFixture.BucketName,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.AddSeconds(2),
            Protocol = Protocol.HTTP
        });

        var before = await Http.GetAsync(url);
        before.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await before.Content.ReadAsStringAsync()).ShouldBe("justificatif");

        await Task.Delay(TimeSpan.FromSeconds(4));
        var after = await Http.GetAsync(url);
        after.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_AnObjectStored_When_ReadingItsServerSideEncryption_Then_ItIsEncryptedAtRest()
    {
        using var client = minio.CreateClient();
        var key = $"sse-{Guid.NewGuid():N}";
        await client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = MinioFixture.BucketName,
            Key = key,
            ContentBody = "chiffre",
            ServerSideEncryptionMethod = ServerSideEncryptionMethod.AWSKMS,
            ServerSideEncryptionKeyManagementServiceKeyId = "healthy-test-key"
        });

        var metadata = await client.GetObjectMetadataAsync(MinioFixture.BucketName, key);

        metadata.ServerSideEncryptionMethod.ShouldBe(ServerSideEncryptionMethod.AWSKMS);
    }
}
