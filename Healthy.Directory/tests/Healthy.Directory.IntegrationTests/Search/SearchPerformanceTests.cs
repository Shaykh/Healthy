using System.Diagnostics;
using Healthy.Directory.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Shouldly;
using Xunit.Abstractions;

namespace Healthy.Directory.IntegrationTests.Search;

/// <summary>
/// CT-14-021 : la recherche publique répond en moins de 300 ms (médiane) sur environ 2 000 entrées. Les lignes sont insérées en masse (la projection elle-même est couverte
/// par <see cref="SearchDirectoryTests"/>) ; la mesure est consignée dans la note de réalisation de l'itération 14.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class SearchPerformanceTests(PostGisFixture postgis, ITestOutputHelper output)
{
    private const int Entries = 2000;

    [Fact]
    public async Task Given_TwoThousandEntries_When_Searching_Then_TheMedianResponseIsUnderThreeHundredMilliseconds()
    {
        await using var world = await SearchWorld.CreateAsync(postgis);
        var (establishment, sites) = await world.CreateEstablishmentAsync("Clinique Perf", new SiteSpec("Site perf", "yopougon", "yopougon-niangon", 5.34, -4.09, "Repere"));
        await using (var connection = await DirectoryDatabase.OpenAsync(world.Database.AdminConnectionString))
        {
            await DirectoryDatabase.ExecuteAsync(connection, """
                INSERT INTO "SearchEntries" ("Kind", "TargetId", "SiteId", "EstablishmentId", "EstablishmentName", "EstablishmentKind", "DisplayName", "NameNormalized", "SearchText",
                    "SpecialtyCodes", "ProfessionCode", "Gender", "CommuneCode", "NeighbourhoodCode", "SiteName", "AddressLine", "Landmark", "OpeningHoursJson", "Latitude", "Longitude",
                    "FeeMinXof", "AcceptsCmu", "Modes", "PaymentMeans", "Verified", "Published", "NextAvailableAt", "SponsoredUntil", "UpdatedAt")
                SELECT 'professional', gen_random_uuid(), @site, @establishment, 'Clinique Perf', 'clinic', 'Praticien ' || n, 'praticien ' || n, 'praticien ' || n || ' pediatrie clinique perf',
                    ARRAY['pediatrie'], 'doctor', CASE WHEN n % 2 = 0 THEN 'female' ELSE 'male' END, 'yopougon', 'yopougon-niangon', 'Site perf', NULL, 'Repere', NULL,
                    5.30 + (n % 100) * 0.0007, -4.10 + (n % 100) * 0.0007, 5000 + n, n % 3 = 0, ARRAY['in_person'], ARRAY['on_site'], true, true,
                    now() + (n || ' hours')::interval, NULL, now()
                FROM generate_series(1, @count) AS n
                """, ("site", sites[0]), ("establishment", establishment), ("count", Entries));
            await DirectoryDatabase.ExecuteAsync(connection, "ANALYZE \"SearchEntries\"");
        }

        var scenarios = new[]
        {
            "q=praticien&lat=5.33&lon=-4.09&radiusKm=10",
            "q=pediatre&commune=yopougon&sort=distance&lat=5.33&lon=-4.09",
            "specialty=pediatrie&gender=female&acceptsCmu=true&maxFeeXof=6000",
            "q=prtaicien 15"
        };
        foreach (var scenario in scenarios)
        {
            await world.SearchAsync(scenario); // échauffement
            var timings = new List<double>();
            for (var i = 0; i < 15; i++)
            {
                var stopwatch = Stopwatch.StartNew();
                await world.SearchAsync(scenario);
                timings.Add(stopwatch.Elapsed.TotalMilliseconds);
            }

            timings.Sort();
            var median = timings[timings.Count / 2];
            output.WriteLine($"CT-14-021 [{Entries} entries] {scenario} : median {median:F1} ms, max {timings[^1]:F1} ms");
            median.ShouldBeLessThan(300, scenario);
        }
    }
}
