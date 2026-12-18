using System.Net.Http.Json;
using System.Text.Json.Nodes;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Healthy.Shared.Testing.Containers;

namespace Healthy.Patient.IntegrationTests.Infrastructure;

/// <summary>
/// Keycloak du dépôt (image <c>healthy-keycloak:test</c> construite depuis <c>docker/keycloak/Dockerfile</c>) avec le realm <c>patients</c> du dépôt importé (itération 13, D6).
/// Le fixture partagé de Healthy.Shared.Testing n'importe que le realm <c>professionals</c> : celui-ci est propre à Patient. Identifiants d'administrateur réservés au conteneur éphémère.
/// </summary>
public sealed class PatientKeycloakFixture : IAsyncLifetime
{
    /// <summary>Realm des patients.</summary>
    public const string Realm = "patients";

    /// <summary>Client confidentiel de Patient (secret de développement du realm exporté).</summary>
    public const string AdminClientId = "healthy-patient-admin";

    /// <summary>Secret de développement du client <see cref="AdminClientId"/>.</summary>
    public const string AdminClientSecret = "healthy-patient-admin-dev-secret";

    private const string AdminUser = "admin";
    private const string AdminPassword = "admin";
    private const int HttpPort = 8080;

    private IContainer? _container;

    private IContainer Container => _container ?? throw new InvalidOperationException("The Keycloak container is not started.");

    /// <summary>URL de Keycloak vue de l'hôte de test, sans barre finale.</summary>
    public string BaseUrl => $"http://{Container.Hostname}:{Container.GetMappedPublicPort(HttpPort)}";

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var root = FindRepositoryRoot();
        await BuildImageAsync(root);

        _container = new ContainerBuilder(KeycloakFixture.Image)
            .WithCommand("start-dev", "--import-realm")
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", AdminUser)
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", AdminPassword)
            .WithEnvironment("KC_HTTP_ENABLED", "true")
            .WithEnvironment("KC_HOSTNAME_STRICT", "false")
            // Simulateur de SMS du dépôt (D4), activé explicitement comme dans docker-compose.yml : le parcours OTP des tests lit le code par GET /realms/patients/sms-simulator/messages.
            .WithEnvironment("KC_SPI_SMS_SENDER__PROVIDER", "simulator")
            .WithEnvironment("KC_SPI_SMS_SENDER__SIMULATOR__ENABLED", "true")
            .WithEnvironment("KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__MAX_SENDS_PER_ADDRESS", "1000")
            .WithResourceMapping(new FileInfo(Path.Combine(root, "docker", "keycloak", "realm-patients.json")), "/opt/keycloak/data/import/")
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

    /// <summary>Client HTTP administrateur du realm maître (jeton <c>admin-cli</c>).</summary>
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

    /// <summary>Crée un compte patient (nom d'utilisateur = numéro de téléphone) et renvoie son identifiant (<c>sub</c>).</summary>
    public async Task<string> CreateUserAsync(string phone)
    {
        using var admin = await CreateAdminClientAsync();
        var response = await admin.PostAsJsonAsync($"/admin/realms/{Realm}/users", new
        {
            username = phone,
            enabled = true,
            attributes = new Dictionary<string, string[]> { ["phone_number"] = [phone] }
        });
        response.EnsureSuccessStatusCode();
        return response.Headers.Location!.Segments[^1];
    }

    /// <summary>Relit l'utilisateur : nom d'utilisateur et attributs (première valeur), ou <see langword="null"/> s'il n'existe pas.</summary>
    public async Task<KeycloakPatientUser?> ReadUserAsync(string userId)
    {
        using var admin = await CreateAdminClientAsync();
        var response = await admin.GetAsync($"/admin/realms/{Realm}/users/{userId}");
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        var user = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
        var attributes = (user["attributes"] as JsonObject ?? [])
            .ToDictionary(pair => pair.Key, pair => pair.Value![0]!.GetValue<string>(), StringComparer.Ordinal);
        var sessionsResponse = await admin.GetAsync($"/admin/realms/{Realm}/users/{userId}/sessions");
        if (sessionsResponse.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null; // utilisateur supprimé entre les deux lectures

        sessionsResponse.EnsureSuccessStatusCode();
        var sessions = (await sessionsResponse.Content.ReadFromJsonAsync<JsonArray>())!;
        return new KeycloakPatientUser(user["username"]!.GetValue<string>(), attributes, sessions.Count);
    }

    private static async Task BuildImageAsync(string root)
    {
        var startInfo = new System.Diagnostics.ProcessStartInfo("docker") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "build", "-f", "docker/keycloak/Dockerfile", "-t", KeycloakFixture.Image, "." })
            startInfo.ArgumentList.Add(argument);
        startInfo.Environment["DOCKER_BUILDKIT"] = "1";
        using var process = System.Diagnostics.Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start the 'docker' process.");
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"docker build of {KeycloakFixture.Image} failed ({process.ExitCode}): {await errors}{await output}");
    }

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

/// <summary>Vue d'un utilisateur du realm <c>patients</c>.</summary>
public sealed record KeycloakPatientUser(string Username, Dictionary<string, string> Attributes, int SessionCount);
