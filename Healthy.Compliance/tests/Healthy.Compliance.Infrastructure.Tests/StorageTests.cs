using System.Web;
using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Infrastructure.Storage;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Healthy.Compliance.Infrastructure.Tests;

public sealed class StorageTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Given_StoredObject_When_Simulator_Then_RoundTripAndFiveMinuteLink()
    {
        var store = new SimulatorDocumentStore(new Clock(Now));
        await store.PutAsync("documents/k1", new MemoryStream([1, 2, 3]), "application/pdf");

        var link = await store.GetReadUrlAsync("documents/k1", IDocumentStore.ReadLinkLifetime);

        store.Contains("documents/k1").ShouldBeTrue();
        link.ExpiresAt.ShouldBe(Now.AddMinutes(5));
        link.Url.ShouldContain("documents/k1");
    }

    [Fact]
    public async Task Given_UnknownObject_When_SimulatorLink_Then_Throws() =>
        await Should.ThrowAsync<FileNotFoundException>(() => new SimulatorDocumentStore(new Clock(Now)).GetReadUrlAsync("documents/none", TimeSpan.FromMinutes(5)));

    [Fact]
    public async Task Given_DeletedObject_When_Simulator_Then_Removed()
    {
        var store = new SimulatorDocumentStore(new Clock(Now));
        await store.PutAsync("documents/k1", new MemoryStream([1]), "image/png");

        await store.DeleteAsync("documents/k1");
        await store.DeleteAsync("documents/k1");

        store.Count.ShouldBe(0);
    }

    [Fact]
    public async Task Given_PublicEndpointDistinctFromTheInternalUrl_When_SigningALink_Then_TheLinkUsesThePublicHostAndLastsFiveMinutes()
    {
        var options = Options.Create(new DocumentStoreOptions
        {
            ServiceUrl = "http://minio:9000",
            PublicEndpoint = "http://localhost:9000",
            AccessKey = "ak",
            SecretKey = "sk",
            BucketName = "healthy-verification-documents"
        });
        using var store = new S3DocumentStore(options, new Clock(DateTime.UtcNow));

        var link = await store.GetReadUrlAsync("documents/k1", IDocumentStore.ReadLinkLifetime);

        var uri = new Uri(link.Url);
        uri.Host.ShouldBe("localhost");
        uri.Port.ShouldBe(9000);
        uri.AbsolutePath.ShouldBe("/healthy-verification-documents/documents/k1");
        // Le SDK mesure la durée en secondes entières depuis la seconde courante : 300 s au plus, un peu moins si la seconde change pendant la signature.
        int.Parse(HttpUtility.ParseQueryString(uri.Query)["X-Amz-Expires"]!).ShouldBeInRange(295, 300);
        link.Url.ShouldNotContain("minio:9000");
    }

    private sealed class Clock(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }
}
