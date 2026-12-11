using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Xunit;

namespace Healthy.Shared.Testing.Containers;

/// <summary>
/// Fixture xUnit qui démarre un conteneur MinIO partagé par toute une collection de tests (conteneur générique de Testcontainers) et crée le seau privé
/// <see cref="BucketName"/> (itération 12, D5). L'image est construite par Testcontainers depuis le même <c>docker/minio/Dockerfile</c> que le <c>docker-compose.yml</c> ; les identifiants et la clé de chiffrement
/// sont réservés aux conteneurs de test éphémères.
/// </summary>
public sealed class MinioFixture : IAsyncLifetime
{
    /// <summary>
    /// Nom de l'image construite depuis <c>docker/minio/Dockerfile</c> (MinIO compilé depuis les sources du tag épinglé : l'image amont <c>minio/minio</c> n'est plus
    /// publiée, dépôt archivé en avril 2026). La même définition sert au <c>docker-compose.yml</c> ; le cache de couches évite de recompiler aux exécutions suivantes.
    /// </summary>
    public const string Image = "healthy-minio:test";

    /// <summary>Nom du seau privé des justificatifs.</summary>
    public const string BucketName = "healthy-verification-documents";

    /// <summary>Identifiant d'accès racine du conteneur de test.</summary>
    public const string AccessKey = "healthy-test-access";

    /// <summary>Secret racine du conteneur de test.</summary>
    public const string SecretKey = "healthy-test-secret-key";

    // Clé statique de test (nom:base64 de 32 octets) : chiffrement côté serveur, comme en développement (D5), en attendant OpenBao.
    private const string KmsSecretKey = "healthy-test-key:MDEyMzQ1Njc4OWFiY2RlZjAxMjM0NTY3ODlhYmNkZWY=";
    private const int S3Port = 9000;

    private IContainer? _container;

    private IContainer Container => _container ?? throw new InvalidOperationException("The MinIO container is not started.");

    /// <summary>URL du service S3 vue de l'hôte de test (disponible après le démarrage).</summary>
    public string ServiceUrl => $"http://{Container.Hostname}:{Container.GetMappedPublicPort(S3Port)}";

    /// <summary>Crée un client S3 (adressage par chemin, signature v4) vers le conteneur.</summary>
    /// <param name="serviceUrl">URL du service à utiliser ; <see cref="ServiceUrl"/> par défaut.</param>
    public IAmazonS3 CreateClient(string? serviceUrl = null) =>
        new AmazonS3Client(
            new BasicAWSCredentials(AccessKey, SecretKey),
            new AmazonS3Config { ServiceURL = serviceUrl ?? ServiceUrl, ForcePathStyle = true, AuthenticationRegion = "us-east-1" });

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var image = new ImageFromDockerfileBuilder()
            .WithName(Image)
            .WithDockerfileDirectory(FindDockerfileDirectory())
            .WithDockerfile("Dockerfile")
            .WithDeleteIfExists(false)
            .Build();
        await image.CreateAsync();

        _container = new ContainerBuilder(image)
            .WithCommand("server", "/data")
            .WithEnvironment("MINIO_ROOT_USER", AccessKey)
            .WithEnvironment("MINIO_ROOT_PASSWORD", SecretKey)
            .WithEnvironment("MINIO_KMS_SECRET_KEY", KmsSecretKey)
            .WithPortBinding(S3Port, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(S3Port).ForPath("/minio/health/ready")))
            .Build();
        await _container.StartAsync();
        using var client = CreateClient();
        await client.PutBucketAsync(new PutBucketRequest { BucketName = BucketName });
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync();
    }

    /// <summary>Remonte l'arborescence depuis le dossier d'exécution jusqu'au dépôt pour trouver <c>docker/minio/Dockerfile</c>.</summary>
    private static string FindDockerfileDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "docker", "minio");
            if (File.Exists(Path.Combine(candidate, "Dockerfile")))
                return candidate;
        }

        throw new DirectoryNotFoundException("docker/minio/Dockerfile was not found above the test output directory.");
    }
}
