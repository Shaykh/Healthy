using System.Net;
using System.Text.Json;
using Healthy.Directory.Domain;
using Healthy.Directory.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace Healthy.Directory.IntegrationTests.Search;

/// <summary>Un site à créer par l'API.</summary>
public sealed record SiteSpec(string Name, string Commune, string? Neighbourhood, double? Latitude, double? Longitude, string Landmark);

/// <summary>
/// Monde de test de la recherche : l'API réelle (base PostGIS, <c>healthy_app</c> sous RLS) et les événements de Staff, d'Appointment et de Compliance remis aux gestionnaires
/// d'intégration réels. Les établissements sont créés, soumis et vérifiés par l'API ; les praticiens arrivent par événements (vérification, appartenance, profil, acte).
/// </summary>
public sealed class SearchWorld : IAsyncDisposable
{
    private static readonly object OpeningHours = new { monday = new[] { "08:00-17:00" } };
    private int _counter;

    private SearchWorld(DirectoryDatabase database, DirectoryApiFactory factory)
    {
        Database = database;
        Factory = factory;
        Client = factory.CreateClient();
    }

    public DirectoryDatabase Database { get; }
    public DirectoryApiFactory Factory { get; }
    public HttpClient Client { get; }

    public static async Task<SearchWorld> CreateAsync(PostGisFixture postgis)
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        return new SearchWorld(database, new DirectoryApiFactory(database));
    }

    /// <summary>Crée un établissement par l'API jusqu'à <c>verified</c> (il devient <c>published</c> avec son premier praticien vérifié).</summary>
    public async Task<(Guid Id, IReadOnlyList<Guid> SiteIds)> CreateEstablishmentAsync(string name, params SiteSpec[] sites)
    {
        var owner = new TestIdentity("kc-pro-" + Interlocked.Increment(ref _counter), "professional");
        var created = await Client.SendAsAsync(owner, HttpMethod.Post, "/api/v1/establishments", new { name, kind = "clinic", legalId = "CI-" + Guid.NewGuid().ToString("N")[..6], phone = "+2250700000000" }, idempotent: true);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var id = (await ReadAsync(created)).GetProperty("id").GetGuid();
        var admin = TestIdentity.EstablishmentAdmin(owner.Subject, id);

        var siteIds = new List<Guid>();
        foreach (var site in sites)
        {
            var response = await Client.SendAsAsync(admin, HttpMethod.Post, $"/api/v1/establishments/{id}/sites", new
            {
                name = site.Name,
                communeCode = site.Commune,
                neighbourhoodCode = site.Neighbourhood,
                addressLine = "Rue " + site.Name,
                landmark = site.Landmark,
                location = site.Latitude is { } lat ? new { latitude = lat, longitude = site.Longitude } : null,
                openingHours = OpeningHours
            }, idempotent: true);
            response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
            siteIds.Add((await ReadAsync(response)).GetProperty("id").GetGuid());
        }

        await SendAsync(new VerificationDocumentAddedIntegrationEvent { DocumentId = Guid.NewGuid(), SubjectKind = "establishment", SubjectId = id, Kind = EstablishmentDocument.AuthorisationKind });
        (await Client.SendAsAsync(admin, HttpMethod.Post, $"/api/v1/establishments/{id}/submit")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Client.SendAsAsync(TestIdentity.Verifier, HttpMethod.Post, $"/api/v1/establishments/{id}/verify")).StatusCode.ShouldBe(HttpStatusCode.OK);
        return (id, siteIds);
    }

    /// <summary>Événements d'un praticien dans un établissement : vérification, appartenance active, profil, acte (dans cet ordre).</summary>
    public IReadOnlyList<IntegrationEvent> PractitionerEvents(
        Guid professionalId, Guid establishmentId, string name, string specialty, string? gender, int fee, int deposit = 0, bool cmuCovered = false, DateTime? at = null)
    {
        var occurredOn = at ?? DateTime.UtcNow;
        return
        [
            new ProfessionalVerifiedIntegrationEvent { ProfessionalId = professionalId, OccurredOn = occurredOn },
            new MembershipChangedIntegrationEvent
            {
                MembershipId = StableId(professionalId, establishmentId), ProfessionalId = professionalId, Roles = ["practitioner"], Status = "active", EstablishmentId = establishmentId, OccurredOn = occurredOn
            },
            new ProfessionalProfileChangedIntegrationEvent
            {
                ProfessionalId = professionalId, DisplayName = name, Gender = gender, Profession = "doctor", SpecialtyCodes = [specialty], Bio = "Bio de " + name, OccurredOn = occurredOn
            },
            new ActChangedIntegrationEvent
            {
                ActId = StableId(professionalId, establishmentId, 1), ProfessionalId = professionalId, EstablishmentId = establishmentId, Label = "Consultation", DurationMinutes = 30,
                FeeXof = fee, DepositXof = deposit, CmuCovered = cmuCovered, OnlineBooking = true, OccurredOn = occurredOn
            }
        ];
    }

    public async Task AddPractitionerAsync(Guid professionalId, Guid establishmentId, string name, string specialty, string? gender, int fee, int deposit = 0, bool cmuCovered = false)
    {
        foreach (var integrationEvent in PractitionerEvents(professionalId, establishmentId, name, specialty, gender, fee, deposit, cmuCovered))
            await SendAsync(integrationEvent);
    }

    /// <summary>Remet un événement au gestionnaire d'intégration réel du service (comme le courtier le ferait).</summary>
    public async Task SendAsync<TEvent>(TEvent integrationEvent) where TEvent : IntegrationEvent
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<TEvent>>().HandleAsync(integrationEvent);
    }

    /// <summary>Remet un événement dont le type n'est connu qu'à l'exécution.</summary>
    public async Task SendAsync(IntegrationEvent integrationEvent)
    {
        using var scope = Factory.Services.CreateScope();
        var handlerType = typeof(IIntegrationEventHandler<>).MakeGenericType(integrationEvent.GetType());
        var handler = scope.ServiceProvider.GetRequiredService(handlerType);
        await (Task)handlerType.GetMethod("HandleAsync")!.Invoke(handler, [integrationEvent, CancellationToken.None])!;
    }

    public async Task<JsonElement> SearchAsync(string query = "")
    {
        var response = await Client.GetAsync("/api/v1/directory/search" + (query.Length == 0 ? string.Empty : "?" + query));
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync(response);
    }

    public async Task<IReadOnlyList<string>> SearchNamesAsync(string query = "") =>
        (await SearchAsync(query)).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("displayName").GetString()!).ToList();

    public async Task<long> CountAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = await DirectoryDatabase.OpenAsync(Database.AdminConnectionString);
        return await DirectoryDatabase.ScalarAsync(connection, sql, parameters);
    }

    /// <summary>Contenu de <c>SearchEntries</c> sans la date de recalcul ni les identifiants (noms à la place), trié : sert à comparer deux états de la projection, y compris entre deux bases.</summary>
    public async Task<string> SnapshotAsync()
    {
        await using var connection = await DirectoryDatabase.OpenAsync(Database.AdminConnectionString);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT "Kind", "DisplayName", "EstablishmentName", "SiteName", "NameNormalized", "SearchText", array_to_string("SpecialtyCodes", ','), "Gender", "CommuneCode",
                   "NeighbourhoodCode", "FeeMinXof", "AcceptsCmu", "NextAvailableAt", "Latitude", "Longitude"
            FROM "SearchEntries" ORDER BY "Kind", "DisplayName", "EstablishmentName", "SiteName"
            """;
        var lines = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            lines.Add(string.Join('|', Enumerable.Range(0, reader.FieldCount).Select(i => reader.IsDBNull(i) ? "~" : Convert.ToString(reader.GetValue(i), System.Globalization.CultureInfo.InvariantCulture))));
        return string.Join('\n', lines);
    }

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    /// <summary>Identifiant déterministe (même entrée, même identifiant) pour que le rejeu cible la même appartenance ou le même acte.</summary>
    private static Guid StableId(Guid first, Guid second, int salt = 0)
    {
        var bytes = first.ToByteArray();
        var other = second.ToByteArray();
        for (var i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)(bytes[i] ^ other[i] ^ (salt * 31));
        return new Guid(bytes);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
    }
}
