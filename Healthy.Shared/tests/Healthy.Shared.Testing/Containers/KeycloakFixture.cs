using System.Net.Http.Json;
using System.Text.Json.Nodes;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Xunit;

namespace Healthy.Shared.Testing.Containers;

/// <summary>
/// Fixture xUnit qui démarre le Keycloak du dépôt (image construite par Testcontainers depuis <c>docker/keycloak/Dockerfile</c>, avec le fournisseur Java) et importe le realm
/// <c>professionals</c> du dépôt (itération 12, D7). Les identifiants de l'administrateur sont réservés au conteneur de test éphémère. Sert à la synchronisation des claims par Staff.
/// </summary>
public sealed class KeycloakFixture : IAsyncLifetime
{
    /// <summary>Nom de l'image construite depuis <c>docker/keycloak/Dockerfile</c> (même définition que la pile ; le cache de couches évite de recompiler).</summary>
    public const string Image = "healthy-keycloak:test";

    /// <summary>Realm des professionnels.</summary>
    public const string Realm = "professionals";

    /// <summary>Client confidentiel de Staff (secret de développement du realm exporté).</summary>
    public const string StaffAdminClientId = "healthy-staff-admin";

    /// <summary>Secret de développement du client <see cref="StaffAdminClientId"/>.</summary>
    public const string StaffAdminClientSecret = "healthy-staff-admin-dev-secret";

    private const string AdminUser = "admin";
    private const string AdminPassword = "admin";
    private const int HttpPort = 8080;

    private IContainer? _container;

    private IContainer Container => _container ?? throw new InvalidOperationException("The Keycloak container is not started.");

    /// <summary>URL de Keycloak vue de l'hôte de test (disponible après le démarrage), sans barre finale.</summary>
    public string BaseUrl => $"http://{Container.Hostname}:{Container.GetMappedPublicPort(HttpPort)}";

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var root = FindRepositoryRoot();
        await BuildImageAsync(root);

        _container = new ContainerBuilder(Image)
            .WithCommand("start-dev", "--import-realm")
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", AdminUser)
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", AdminPassword)
            .WithEnvironment("KC_HTTP_ENABLED", "true")
            .WithEnvironment("KC_HOSTNAME_STRICT", "false")
            .WithResourceMapping(new FileInfo(Path.Combine(root, "docker", "keycloak", "realm-professionals.json")), "/opt/keycloak/data/import/")
            .WithPortBinding(HttpPort, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(HttpPort).ForPath($"/realms/{Realm}")))
            .Build();
        await _container.StartAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync();
    }

    /// <summary>Client HTTP authentifié comme administrateur du realm maître (jeton <c>admin-cli</c>), pour préparer et relire les utilisateurs du realm.</summary>
    public async Task<HttpClient> CreateAdminClientAsync()
    {
        using var tokenClient = new HttpClient { BaseAddress = new Uri(BaseUrl) };
        var response = await tokenClient.PostAsync("/realms/master/protocol/openid-connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = "admin-cli",
            ["username"] = AdminUser,
            ["password"] = AdminPassword
        }));
        response.EnsureSuccessStatusCode();
        var token = (await response.Content.ReadFromJsonAsync<JsonObject>())!["access_token"]!.GetValue<string>();
        var client = new HttpClient { BaseAddress = new Uri(BaseUrl) };
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Crée un utilisateur du realm <c>professionals</c> (adresse vérifiée) et renvoie son identifiant (<c>sub</c>).</summary>
    public async Task<string> CreateUserAsync(string email)
    {
        using var admin = await CreateAdminClientAsync();
        var response = await admin.PostAsJsonAsync($"/admin/realms/{Realm}/users", new
        {
            username = email,
            email,
            firstName = "Aya",
            lastName = "Kouassi",
            enabled = true,
            emailVerified = true
        });
        response.EnsureSuccessStatusCode();
        return response.Headers.Location!.Segments[^1];
    }

    /// <summary>
    /// Construit l'image par la commande <c>docker build</c> (BuildKit) : le <c>Dockerfile</c> utilise <c>COPY --chmod</c>, que le constructeur classique de l'API Docker
    /// utilisé par Testcontainers refuse. Le cache de couches évite de recompiler le fournisseur Java aux exécutions suivantes.
    /// </summary>
    private static async Task BuildImageAsync(string root)
    {
        var startInfo = new System.Diagnostics.ProcessStartInfo("docker") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "build", "-f", "docker/keycloak/Dockerfile", "-t", Image, "." })
            startInfo.ArgumentList.Add(argument);
        startInfo.Environment["DOCKER_BUILDKIT"] = "1";
        using var process = System.Diagnostics.Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start the 'docker' process.");
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"docker build of {Image} failed ({process.ExitCode}): {await errors}{await output}");
    }

    /// <summary>Remonte l'arborescence depuis le dossier d'exécution jusqu'au dépôt pour trouver <c>docker/keycloak/Dockerfile</c>.</summary>
    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "docker", "keycloak", "Dockerfile")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("docker/keycloak/Dockerfile was not found above the test output directory.");
    }
}
