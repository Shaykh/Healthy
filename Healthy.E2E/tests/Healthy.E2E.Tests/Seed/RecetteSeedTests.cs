using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>
/// Catégorie <c>Seed</c> (D13) : crée puis contrôle le jeu de données de recette par l'API. Les tests sont ignorés sans <c>E2E__SeedEnabled=true</c>
/// (voir <see cref="SeedFactAttribute"/>) ; ils se relancent sans doublon.
/// </summary>
[Collection(E2ECollection.Name)]
[Trait("Category", "Seed")]
public sealed class RecetteSeedTests
{
    private readonly GatewayE2EFixture _fixture;

    public RecetteSeedTests(GatewayE2EFixture fixture) => _fixture = fixture;

    [SeedFact]
    public async Task Given_TheGateway_When_SeedingTheRecetteDataset_Then_TheDirectoryHoldsExactlyTheExpectedEntriesWithoutDuplicates()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The seed requires E2E:AuthMode=Keycloak.");

        var seeder = new RecetteSeeder(_fixture);
        await seeder.RunAsync();

        seeder.ProfessionalIds.Count.ShouldBe(12);
        seeder.EstablishmentIds.Count.ShouldBe(6);
        seeder.ProfessionalIds.Values.Distinct().Count().ShouldBe(12);
        seeder.EstablishmentIds.Values.Distinct().Count().ShouldBe(6);

        // Annuaire (projection asynchrone) : 11 praticiens publiés (le douzième est suspendu), chacun sur une seule ligne (regroupement), 6 établissements.
        var suspendedId = seeder.ProfessionalIds[RecetteDataSet.SuspendedProfessionalIndex];
        var expectedProfessionals = seeder.ProfessionalIds.Where(p => p.Key != RecetteDataSet.SuspendedProfessionalIndex).Select(p => p.Value).Order().ToList();
        var professionals = await EventuallyAsync("pageSize=100", seeder, "professional", ids => ids.SequenceEqual(expectedProfessionals), "the 11 published professionals, one row each, the suspended one absent");
        professionals.ShouldBe(expectedProfessionals);
        professionals.ShouldNotContain(suspendedId);
        (await EventuallyAsync("pageSize=100", seeder, "establishment", ids => ids.Count == 6, "the 6 establishments")).Count.ShouldBe(6);

        // Établissements conventionnés : filtre « CMU acceptée » après l'import du catalogue (D9, projection asynchrone).
        var conventioned = RecetteDataSet.Establishments.Where(e => e.Conventioned).Select(e => seeder.EstablishmentIds[e.Index]).Order().ToList();
        (await EventuallyAsync("acceptsCmu=true&pageSize=100", seeder, "establishment", ids => ids.SequenceEqual(conventioned), "exactly the conventioned establishments")).ShouldBe(conventioned);
    }

    [SeedFact]
    public async Task Given_TheSeededDataset_When_Searching_Then_AccentsTyposAndCommunesWorkAndTheTimingsAreReported()
    {
        // Les tests de la catégorie Seed ne dépendent pas de leur ordre : le jeu (idempotent) est assuré d'abord.
        await new RecetteSeeder(_fixture).RunAsync();

        // « pediatre » sans accent à Yopougon : les pédiatres publiés (praticiens 1 et 7) sont trouvés, le suspendu (12) jamais. Le texte porte aussi sur le nom de
        // l'établissement (D3) : la cardiologue du cabinet de pédiatrie (praticien 3) répond légitimement, d'où l'absence de test d'égalité stricte.
        // Attente de l'état final complet (cohérence à terme) : les deux pédiatres présents ET le suspendu absent, avec un délai borné.
        const string Pediatrics = "q=pediatre&commune=yopougon";
        var professionalNames = await SeedWait.UntilAsync(
            "both paediatricians (Aya Konaté, Awa Coulibaly) present and the suspended professional (Estelle Boni) absent",
            async () => (await SearchAsync(Pediatrics)).Where(i => i.GetProperty("kind").GetString() == "professional").Select(i => i.GetProperty("displayName").GetString()!).ToList(),
            names => names.Contains("Aya Konaté") && names.Contains("Awa Coulibaly") && !names.Contains("Estelle Boni"),
            names => string.Join(", ", names));
        professionalNames.ShouldContain("Aya Konaté");
        professionalNames.ShouldContain("Awa Coulibaly");
        professionalNames.ShouldNotContain("Estelle Boni");

        // Faute de frappe légère (RG-023) : même projection asynchrone, donc attente bornée de l'état attendu.
        await SeedWait.UntilAsync(
            "the light typo 'pediatrre' finds Aya Konaté (RG-023)",
            async () => (await SearchAsync("q=pediatrre&commune=yopougon")).Select(i => i.GetProperty("displayName").GetString()!).ToList(),
            names => names.Contains("Aya Konaté"),
            names => string.Join(", ", names));

        // CT-14-021 : médiane de 15 appels par la Gateway, consignée dans le journal du test.
        foreach (var query in new[] { "q=pediatre&commune=yopougon", "lat=5.341&lon=-4.091&radiusKm=10&sort=distance", "specialty=cardiologie" })
        {
            var timings = new List<double>();
            for (var i = 0; i < 15; i++)
            {
                var watch = Stopwatch.StartNew();
                (await GetAnonymousAsync($"/api/v1/directory/search?{query}")).StatusCode.ShouldBe(HttpStatusCode.OK);
                timings.Add(watch.Elapsed.TotalMilliseconds);
            }

            timings.Sort();
            Console.WriteLine($"SEED-TIMING search '{query}' via Gateway: median {timings[timings.Count / 2]:0.0} ms, max {timings[^1]:0.0} ms");
        }
    }

    /// <summary>Relit la recherche jusqu'à ce que la condition soit vraie (projection asynchrone) ou 90 s (<see cref="TimeoutException"/> explicite) ; renvoie les identifiants du jeu, triés.</summary>
    private Task<List<Guid>> EventuallyAsync(string query, RecetteSeeder seeder, string kind, Func<List<Guid>, bool> done, string expected)
    {
        var known = kind == "professional" ? seeder.ProfessionalIds.Values.ToHashSet() : seeder.EstablishmentIds.Values.ToHashSet();
        return SeedWait.UntilAsync(
            $"{kind} search '{query}': {expected}",
            async () => (await SearchAsync(query)).Where(i => i.GetProperty("kind").GetString() == kind && known.Contains(i.GetProperty("id").GetGuid()))
                .Select(i => i.GetProperty("id").GetGuid()).Order().ToList(),
            done,
            ids => $"{ids.Count} id(s): {string.Join(", ", ids)}");
    }

    private async Task<List<JsonElement>> SearchAsync(string query)
    {
        var response = await GetAnonymousAsync($"/api/v1/directory/search?{query}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync()).GetProperty("items").EnumerateArray().ToList();
    }

    /// <summary>GET anonyme par la Gateway ; la limitation de débit des routes anonymes (429) est attendue puis la requête reprise.</summary>
    private async Task<HttpResponseMessage> GetAnonymousAsync(string path)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var response = await _fixture.SendAsync(HttpMethod.Get, path, authenticated: false);
            if (response.StatusCode != HttpStatusCode.TooManyRequests)
                return response;
            await Task.Delay(TimeSpan.FromSeconds(61));
        }

        throw new TimeoutException($"'{path}' stayed rate-limited.");
    }
}
