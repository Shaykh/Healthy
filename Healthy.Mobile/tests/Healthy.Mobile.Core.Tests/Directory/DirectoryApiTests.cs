using System.Net;
using System.Text;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Directory;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

/// <summary>Adaptateur du port de l'annuaire sur le client Kiota généré : chemins, paramètres, en-tête d'idempotence, conversions et erreurs problem+json.</summary>
public class DirectoryApiTests
{
    private sealed class Recorder : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public Recorder(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            _respond = respond;
        }

        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(_respond(request));
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK, string mediaType = "application/json") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    private static (DirectoryApi Api, Recorder Recorder) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var recorder = new Recorder(respond);
        var client = HealthyApiClientFactory.Create(new HealthyApiOptions { BaseUrl = "http://gateway.test" }, recorder);
        return (new DirectoryApi(client), recorder);
    }

    private const string PageJson = """
        {"items":[{"id":"11111111-1111-1111-1111-111111111111","kind":"professional","siteId":"22222222-2222-2222-2222-222222222222","displayName":"Dr Kouassi",
         "specialties":["PED"],"commune":"Yopougon","neighbourhood":"Sideci","landmark":"Pres du marche","distanceMeters":1200,"feeMinXof":15000,"acceptsCmu":true,
         "verified":true,"sponsored":false,"location":{"latitude":5.34,"longitude":-4.08}}],"page":2,"pageSize":20,"totalCount":41}
        """;

    [Fact]
    public async Task Given_Criteria_When_Searching_Then_TheQueryCarriesEveryFilterAndTheResultIsConverted()
    {
        var (api, recorder) = Create(_ => Json(PageJson));

        var result = await api.SearchAsync(new SearchCriteria
        {
            Query = "pediatre",
            Specialty = "PED",
            Commune = "YOP",
            Position = new GeoPosition(5.3364, -4.0267),
            RadiusKm = 10,
            AcceptsCmu = true,
            MaxFeeXof = 20000,
            Mode = "in_person",
            Gender = "female",
            Sort = "distance",
            Page = 2,
            Fields = "displayName,commune",
        });

        var query = recorder.Requests.Single().RequestUri!.Query;
        recorder.Requests.Single().RequestUri!.AbsolutePath.ShouldBe("/api/v1/directory/search");
        query.ShouldContain("q=pediatre");
        query.ShouldContain("specialty=PED");
        query.ShouldContain("commune=YOP");
        query.ShouldContain("lat=5.3364");
        query.ShouldContain("lon=-4.0267");
        query.ShouldContain("radiusKm=10");
        query.ShouldContain("acceptsCmu=true");
        query.ShouldContain("maxFeeXof=20000");
        query.ShouldContain("mode=in_person");
        query.ShouldContain("gender=female");
        query.ShouldContain("sort=distance");
        query.ShouldContain("page=2");
        query.ShouldContain("pageSize=20");
        query.ShouldContain("fields=displayName%2Ccommune");

        result.IsSuccess.ShouldBeTrue();
        var page = result.Value!;
        page.TotalCount.ShouldBe(41);
        page.HasMore.ShouldBeTrue();
        var entry = page.Items.Single();
        entry.Kind.ShouldBe(DirectoryKinds.Professional);
        entry.DisplayName.ShouldBe("Dr Kouassi");
        entry.DistanceMeters.ShouldBe(1200);
        entry.FeeMinXof.ShouldBe(15000);
        entry.AcceptsCmu.ShouldBeTrue();
        entry.Specialties.ShouldBe(["PED"]);
        entry.Position.ShouldBe(new GeoPosition(5.34, -4.08));
    }

    [Fact]
    public async Task Given_NoPosition_When_Searching_Then_NeitherLatLonNorRadiusIsSent()
    {
        var (api, recorder) = Create(_ => Json(PageJson));

        await api.SearchAsync(new SearchCriteria { Query = "x" });

        var query = recorder.Requests.Single().RequestUri!.Query;
        query.ShouldNotContain("lat=");
        query.ShouldNotContain("lon=");
        query.ShouldNotContain("radiusKm");
        query.ShouldNotContain("acceptsCmu");
        query.ShouldNotContain("fields");
    }

    [Fact]
    public async Task Given_AProblem_When_Searching_Then_TheStableCodeIsReturned()
    {
        var (api, _) = Create(_ => Json("""{"status":400,"code":"directory.invalid_search","title":"x"}""", HttpStatusCode.BadRequest, "application/problem+json"));

        var result = await api.SearchAsync(new SearchCriteria());

        result.IsSuccess.ShouldBeFalse();
        result.Problem!.Code.ShouldBe("directory.invalid_search");
        result.Problem.Status.ShouldBe(400);
    }

    [Fact]
    public async Task Given_ANetworkFailure_When_Searching_Then_AConnectivityProblemIsReturned()
    {
        var (api, _) = Create(_ => throw new HttpRequestException("down"));

        var result = await api.SearchAsync(new SearchCriteria());

        result.IsSuccess.ShouldBeFalse();
        result.Problem!.IsConnectivity().ShouldBeTrue();
    }

    [Fact]
    public async Task Given_AProfessionalProfile_When_Loading_Then_ActsSitesAndPositionAreConverted()
    {
        const string body = """
            {"id":"11111111-1111-1111-1111-111111111111","displayName":"Dr Kouassi","profession":"medecin","gender":"female","bio":"Pediatre","verified":true,"feeMinXof":15000,
             "specialties":["PED"],"acceptedPaymentMeans":["on_site","online"],
             "acts":[{"id":"33333333-3333-3333-3333-333333333333","label":"Consultation","durationMinutes":30,"feeXof":15000,"depositXof":3000,"cmuCovered":true}],
             "practiceSites":[{"id":"22222222-2222-2222-2222-222222222222","establishmentId":"44444444-4444-4444-4444-444444444444","establishmentName":"Clinique Soleil",
              "name":"Cabinet","commune":"Yopougon","neighbourhood":"Sideci","addressLine":"Rue 12","landmark":"Pres du marche","location":{"latitude":5.34,"longitude":-4.08}}]}
            """;
        var (api, recorder) = Create(_ => Json(body));

        var result = await api.GetProfessionalAsync(Guid.Parse("11111111-1111-1111-1111-111111111111"));

        recorder.Requests.Single().RequestUri!.AbsolutePath.ShouldBe("/api/v1/directory/professionals/11111111-1111-1111-1111-111111111111");
        var profile = result.Value!;
        profile.DisplayName.ShouldBe("Dr Kouassi");
        profile.Verified.ShouldBeTrue();
        profile.FeeMinXof.ShouldBe(15000);
        profile.Acts.Single().DepositXof.ShouldBe(3000);
        profile.Acts.Single().CmuCovered.ShouldBeTrue();
        profile.Sites.Single().Position.ShouldBe(new GeoPosition(5.34, -4.08));
        profile.Sites.Single().EstablishmentName.ShouldBe("Clinique Soleil");
        profile.AcceptedPaymentMeans.ShouldBe(["on_site", "online"]);
    }

    [Fact]
    public async Task Given_AnUnpublishedProfile_When_Loading_Then_NotFoundCodeIsReturned()
    {
        var (api, _) = Create(_ => Json("""{"status":404,"code":"directory.not_found"}""", HttpStatusCode.NotFound, "application/problem+json"));

        var result = await api.GetEstablishmentAsync(Guid.NewGuid());

        result.Problem!.Code.ShouldBe("directory.not_found");
    }

    [Fact]
    public async Task Given_AnEstablishmentProfile_When_Loading_Then_SitesAndPractitionersAreConverted()
    {
        const string body = """
            {"id":"44444444-4444-4444-4444-444444444444","name":"Clinique Soleil","kind":"clinic","verified":true,"acceptsCmu":true,"services":["PED"],
             "acceptedPaymentMeans":["on_site"],
             "sites":[{"id":"22222222-2222-2222-2222-222222222222","name":"Siege","commune":"Yopougon","openingHours":{"mon-fri":"08:00-17:00"}}],
             "practitioners":[{"id":"11111111-1111-1111-1111-111111111111","displayName":"Dr Kouassi","specialties":["PED"],"verified":true}]}
            """;
        var (api, recorder) = Create(_ => Json(body));

        var result = await api.GetEstablishmentAsync(Guid.Parse("44444444-4444-4444-4444-444444444444"));

        recorder.Requests.Single().RequestUri!.AbsolutePath.ShouldBe("/api/v1/directory/establishments/44444444-4444-4444-4444-444444444444");
        result.Value!.Name.ShouldBe("Clinique Soleil");
        result.Value.AcceptsCmu.ShouldBeTrue();
        result.Value.Practitioners.Single().DisplayName.ShouldBe("Dr Kouassi");
        result.Value.Sites.Single().Position.ShouldBeNull();
        result.Value.Sites.Single().OpeningHours.ShouldBe("mon-fri : 08:00 – 17:00");
    }

    [Fact]
    public async Task Given_AReferentialKind_When_Listing_Then_CodesAndLabelsAreReturned()
    {
        var (api, recorder) = Create(_ => Json("""[{"code":"PED","label":"Pediatrie"},{"label":"sans code"}]"""));

        var result = await api.ListReferentialAsync("specialties");

        recorder.Requests.Single().RequestUri!.AbsolutePath.ShouldBe("/api/v1/directory/referentials/specialties");
        result.Value.ShouldBe([new ReferentialEntry("PED", "Pediatrie")]);
    }

    [Fact]
    public async Task Given_Favorites_When_Listing_Then_UnavailableOnesAreFlagged()
    {
        const string body = """[{"id":"11111111-1111-1111-1111-111111111111","targetKind":"professional","targetId":"22222222-2222-2222-2222-222222222222","displayName":"Dr A","available":false}]""";
        var (api, recorder) = Create(_ => Json(body));

        var result = await api.ListFavoritesAsync();

        recorder.Requests.Single().RequestUri!.AbsolutePath.ShouldBe("/api/v1/patients/me/favorites");
        result.Value!.Single().Available.ShouldBeFalse();
        result.Value!.Single().TargetKind.ShouldBe(DirectoryKinds.Professional);
    }

    [Fact]
    public async Task Given_ATarget_When_AddingAFavorite_Then_TheRequestIsIdempotentAndCarriesTheKind()
    {
        string? body = null;
        var (api, recorder) = Create(request =>
        {
            body = request.Content!.ReadAsStringAsync().Result;
            return Json("""{"id":"11111111-1111-1111-1111-111111111111","targetKind":"establishment","targetId":"22222222-2222-2222-2222-222222222222","displayName":"Clinique","available":true}""", HttpStatusCode.Created);
        });
        var target = Guid.Parse("22222222-2222-2222-2222-222222222222");

        var result = await api.AddFavoriteAsync(DirectoryKinds.Establishment, target);

        recorder.Requests.Single().Method.ShouldBe(HttpMethod.Post);
        Guid.TryParse(recorder.Requests.Single().Headers.GetValues("Idempotency-Key").Single(), out _).ShouldBeTrue();
        body!.ShouldContain("\"targetKind\":\"establishment\"");
        body!.ShouldContain(target.ToString());
        result.Value!.DisplayName.ShouldBe("Clinique");
    }

    [Theory]
    [InlineData("patient.favorite_limit_reached")]
    [InlineData("patient.favorite_already_exists")]
    public async Task Given_AConflict_When_AddingAFavorite_Then_TheStableCodeIsReturned(string code)
    {
        var (api, _) = Create(_ => Json($$"""{"status":409,"code":"{{code}}"}""", HttpStatusCode.Conflict, "application/problem+json"));

        var result = await api.AddFavoriteAsync(DirectoryKinds.Professional, Guid.NewGuid());

        result.Problem!.Code.ShouldBe(code);
    }

    [Fact]
    public async Task Given_AFavorite_When_Removing_Then_ADeleteIsSentAndAMissingOneGivesItsCode()
    {
        var id = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var (api, recorder) = Create(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        (await api.RemoveFavoriteAsync(id)).IsSuccess.ShouldBeTrue();
        recorder.Requests.Single().Method.ShouldBe(HttpMethod.Delete);
        recorder.Requests.Single().RequestUri!.AbsolutePath.ShouldBe($"/api/v1/patients/me/favorites/{id}");

        var (failing, _) = Create(_ => Json("""{"status":404,"code":"patient.favorite_not_found"}""", HttpStatusCode.NotFound, "application/problem+json"));
        (await failing.RemoveFavoriteAsync(id)).Problem!.Code.ShouldBe("patient.favorite_not_found");
    }

    [Fact]
    public async Task Given_TheCatalog_When_Loading_Then_ServicesDatesAndEstablishmentsAreConverted()
    {
        const string body = """
            {"source":"recette, fictif","referenceDate":"2026-12-01","updatedAt":"2026-12-02T08:00:00Z",
             "coveredServices":[{"code":"CONS","label":"Consultation generale","patientShareRate":0.3}],
             "conventionedEstablishmentIds":["44444444-4444-4444-4444-444444444444"]}
            """;
        var (api, recorder) = Create(_ => Json(body));

        var result = await api.GetCoverageCatalogAsync();

        recorder.Requests.Single().RequestUri!.AbsolutePath.ShouldBe("/api/v1/coverage/catalog");
        var catalog = result.Value!;
        catalog.Source.ShouldBe("recette, fictif");
        catalog.ReferenceDate.ShouldBe(new DateOnly(2026, 12, 1));
        catalog.UpdatedAt.ShouldBe(new DateTimeOffset(2026, 12, 2, 8, 0, 0, TimeSpan.Zero));
        catalog.Services.Single().PatientShareRate.ShouldBe(0.3);
        catalog.ConventionedEstablishmentIds.Single().ShouldBe(Guid.Parse("44444444-4444-4444-4444-444444444444"));
    }

    [Fact]
    public async Task Given_NoCatalog_When_Loading_Then_TheMissingCodeIsReturned()
    {
        var (api, _) = Create(_ => Json("""{"status":404,"code":"compliance.coverage_catalog_missing"}""", HttpStatusCode.NotFound, "application/problem+json"));

        var result = await api.GetCoverageCatalogAsync();

        result.Problem!.Code.ShouldBe("compliance.coverage_catalog_missing");
    }
}
