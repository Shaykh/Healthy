using System.Net;
using System.Text;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Patients;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Patients;

/// <summary>Adaptateur du port sur le client Kiota généré : chemins, en-tête d'idempotence, conversions et erreurs problem+json.</summary>
public class PatientAccountApiTests
{
    private sealed class Recorder : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public Recorder(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            _respond = respond;
        }

        public List<HttpRequestMessage> Requests { get; } = [];

        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return _respond(request);
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK, string mediaType = "application/json") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    private static (PatientAccountApi Api, Recorder Recorder) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var recorder = new Recorder(respond);
        var client = HealthyApiClientFactory.Create(new HealthyApiOptions { BaseUrl = "http://gateway.test" }, recorder);
        return (new PatientAccountApi(client), recorder);
    }

    private const string ProfileJson = """
        {"id":"11111111-1111-1111-1111-111111111111","firstName":"Awa","lastName":"Kone","dateOfBirth":"1990-04-02","gender":"female","phone":"+2250700000001",
         "communeCode":"ABJ","emergencyContact":{"name":"Moussa","phone":"+2250700000002"},"status":"deletion_pending","deletionEffectiveAt":"2027-01-10T00:00:00Z",
         "deletionCancelledAt":"2026-12-01T08:00:00Z","missingFields":["gender","dateOfBirth"],"relationship":"child","legalRepresentative":false,
         "coverages":[{"kind":"cmu","number":"123","verified":false}]}
        """;

    [Fact]
    public async Task Given_ProfileJson_When_GettingProfile_Then_ConvertedToModel()
    {
        var (api, recorder) = Create(_ => Json(ProfileJson));

        var result = await api.GetProfileAsync();

        recorder.Requests[0].RequestUri!.AbsolutePath.ShouldBe("/api/v1/patients/me");
        var profile = result.Value!;
        profile.FirstName.ShouldBe("Awa");
        profile.DateOfBirth.ShouldBe(new DateOnly(1990, 4, 2));
        profile.IsDeletionPending.ShouldBeTrue();
        profile.DeletionCancelledAt.ShouldBe(DateTimeOffset.Parse("2026-12-01T08:00:00Z"));
        profile.MissingFields.ShouldBe(["gender", "dateOfBirth"]);
        profile.LegalRepresentative.ShouldBe(false);
        profile.Coverages.ShouldHaveSingleItem().ShouldBe(new CoverageModel("cmu", "123", null, null, false));
        profile.EmergencyContact!.Name.ShouldBe("Moussa");
    }

    [Fact]
    public async Task Given_Problem404_When_GettingProfile_Then_FailureWithStatus()
    {
        var (api, _) = Create(_ => Json("""{"status":404,"code":"common.route_not_found"}""", HttpStatusCode.NotFound, "application/problem+json"));

        var result = await api.GetProfileAsync();

        result.IsSuccess.ShouldBeFalse();
        result.Problem!.Status.ShouldBe(404);
    }

    [Fact]
    public async Task Given_StablePatientCode_When_Saving_Then_ProblemKeepsTheCode()
    {
        var (api, _) = Create(_ => Json("""{"status":400,"code":"patient.underage"}""", HttpStatusCode.BadRequest, "application/problem+json"));

        var result = await api.SaveProfileAsync(new PatientProfileForm("A", "B", new DateOnly(2015, 1, 1), "female", null, null, null, null, []));

        result.Problem!.Code.ShouldBe("patient.underage");
    }

    [Fact]
    public async Task Given_Form_When_Saving_Then_PutWithCoverageAndDate()
    {
        var (api, recorder) = Create(_ => Json(ProfileJson));

        await api.SaveProfileAsync(new PatientProfileForm("Awa", "Kone", new DateOnly(1990, 4, 2), "female", "a@b.ci", "Rue 1", "ABJ",
            new EmergencyContactModel("Moussa", "+2250700000002"), [new CoverageModel("insurance", "9", "NSIA", new DateOnly(2027, 1, 1), false)]));

        recorder.Requests[0].Method.ShouldBe(HttpMethod.Put);
        var body = recorder.Bodies[0];
        body.ShouldContain("\"dateOfBirth\":\"1990-04-02\"");
        body.ShouldContain("\"kind\":\"insurance\"");
        body.ShouldContain("\"communeCode\":\"ABJ\"");
        body.ShouldContain("\"insurerCode\":\"NSIA\"");
    }

    [Fact]
    public async Task Given_NetworkFailure_When_Calling_Then_UpstreamUnavailableProblem()
    {
        var (api, _) = Create(_ => throw new HttpRequestException("down"));

        var result = await api.GetProfileAsync();

        result.Problem!.Code.ShouldBe("gateway.upstream_unavailable");
    }

    [Fact]
    public async Task Given_UnmappedStatus_When_Calling_Then_GenericCodeOfTheStatus()
    {
        var (api, _) = Create(_ => Json("{}", HttpStatusCode.Conflict));

        var result = await api.ListDependentsAsync();

        result.Problem!.Code.ShouldBe("common.conflict");
    }

    [Fact]
    public async Task Given_DependentsJsonWithGuardians_When_Listing_Then_GuardiansAreConverted()
    {
        var json = """
            [{"id":"22222222-2222-2222-2222-222222222222","firstName":"Lou","lastName":"Kone","relationship":"child","legalRepresentative":true,
              "guardians":[{"firstName":"Awa","lastName":"Kone","legalRepresentative":true,"self":true},{"firstName":"Issa","lastName":"Traore","legalRepresentative":false,"self":false}]}]
            """;
        var (api, _) = Create(_ => Json(json));

        var result = await api.ListDependentsAsync();

        var guardians = result.Value.ShouldHaveSingleItem().Guardians;
        guardians.Count.ShouldBe(2);
        guardians[0].ShouldBe(new DependentGuardianModel("Awa", "Kone", true, true));
        guardians[1].ShouldBe(new DependentGuardianModel("Issa", "Traore", false, false));
    }

    [Fact]
    public async Task Given_DependentsJson_When_Listing_Then_ConvertedList()
    {
        var (api, recorder) = Create(_ => Json($"[{ProfileJson}]"));

        var result = await api.ListDependentsAsync();

        recorder.Requests[0].RequestUri!.AbsolutePath.ShouldBe("/api/v1/patients/me/dependents");
        result.Value.ShouldHaveSingleItem().Relationship.ShouldBe("child");
    }

    [Fact]
    public async Task Given_Dependent_When_AddingUpdatingRemoving_Then_RoutesAndIdempotencyKey()
    {
        var id = Guid.NewGuid();
        var form = new DependentForm("Lou", "Kone", new DateOnly(2020, 5, 1), null, "child", true);
        var (api, recorder) = Create(r => r.Method == HttpMethod.Delete ? new HttpResponseMessage(HttpStatusCode.NoContent) : Json(ProfileJson, HttpStatusCode.OK));

        await api.AddDependentAsync(form);
        await api.UpdateDependentAsync(id, form);
        var removed = await api.RemoveDependentAsync(id);
        await api.AddGuardianAsync(id, "+2250700000009", false);

        removed.IsSuccess.ShouldBeTrue();
        recorder.Requests.Select(r => $"{r.Method} {r.RequestUri!.AbsolutePath}").ShouldBe(
        [
            "POST /api/v1/patients/me/dependents",
            $"PUT /api/v1/patients/me/dependents/{id}",
            $"DELETE /api/v1/patients/me/dependents/{id}",
            $"POST /api/v1/patients/me/dependents/{id}/guardians",
        ]);
        Guid.TryParse(recorder.Requests[0].Headers.GetValues("Idempotency-Key").Single(), out _).ShouldBeTrue();
        Guid.TryParse(recorder.Requests[3].Headers.GetValues("Idempotency-Key").Single(), out _).ShouldBeTrue();
        recorder.Bodies[3].ShouldContain("2250700000009");
    }

    [Fact]
    public async Task Given_RemovalRefused_When_Removing_Then_FailureResult()
    {
        var (api, _) = Create(_ => Json("""{"status":409,"code":"patient.last_legal_representative"}""", HttpStatusCode.Conflict, "application/problem+json"));

        var result = await api.RemoveDependentAsync(Guid.NewGuid());

        result.IsSuccess.ShouldBeFalse();
        result.Problem!.Code.ShouldBe("patient.last_legal_representative");
    }

    [Fact]
    public async Task Given_ConsentsJson_When_Getting_Then_PatientIdQueryAndModel()
    {
        var dependent = Guid.NewGuid();
        var (api, recorder) = Create(_ => Json("""{"patientId":"22222222-2222-2222-2222-222222222222","consentsComplete":true,"items":[{"id":"33333333-3333-3333-3333-333333333333","kind":"terms_of_use","version":"2026-12","grantedAt":"2026-12-01T00:00:00Z"}]}"""));

        var result = await api.GetConsentsAsync(dependent);

        recorder.Requests[0].RequestUri!.Query.ShouldContain($"patientId={dependent}");
        result.Value!.ConsentsComplete.ShouldBeTrue();
        result.Value.Items.ShouldHaveSingleItem().IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_Requirements_When_Getting_Then_KindsAndTexts()
    {
        var (api, recorder) = Create(_ => Json("""{"items":[{"kind":"terms_of_use","version":"2026-12","required":true,"text":"CGU"},{"kind":"data_processing","version":"2026-12","required":true,"text":"Donnees"}]}"""));

        var result = await api.GetConsentRequirementsAsync();

        recorder.Requests[0].RequestUri!.AbsolutePath.ShouldBe("/api/v1/consents/requirements");
        result.Value!.Select(r => r.Kind).ShouldBe(["terms_of_use", "data_processing"]);
        result.Value![0].Text.ShouldBe("CGU");
    }

    [Theory]
    [InlineData("terms_of_use")]
    [InlineData("data_processing")]
    [InlineData("health_data_processing")]
    [InlineData("teleconsultation")]
    [InlineData("record_sharing")]
    [InlineData("marketing")]
    public async Task Given_KnownKind_When_Granting_Then_PostedWithIdempotencyKey(string kind)
    {
        var patient = Guid.NewGuid();
        var (api, recorder) = Create(_ => Json("""{"id":"33333333-3333-3333-3333-333333333333","kind":"terms_of_use","version":"v"}""", HttpStatusCode.Created));

        var result = await api.GrantConsentAsync(kind, "2026-12", patient);

        result.IsSuccess.ShouldBeTrue();
        recorder.Bodies[0].ShouldContain($"\"kind\":\"{kind}\"");
        recorder.Bodies[0].ShouldContain(patient.ToString());
        recorder.Requests[0].Headers.Contains("Idempotency-Key").ShouldBeTrue();
    }

    [Fact]
    public async Task Given_UnknownKind_When_Granting_Then_Throws()
    {
        var (api, _) = Create(_ => Json("{}"));

        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => api.GrantConsentAsync("nope", "v", null));
    }

    [Fact]
    public async Task Given_Consent_When_Revoking_Then_PostOnItsRevokeRoute()
    {
        var id = Guid.NewGuid();
        var (api, recorder) = Create(_ => Json($$"""{"id":"{{id}}","kind":"marketing","version":"v","revokedAt":"2026-12-02T00:00:00Z"}"""));

        var result = await api.RevokeConsentAsync(id);

        recorder.Requests[0].RequestUri!.AbsolutePath.ShouldBe($"/api/v1/consents/{id}/revoke");
        result.Value!.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_Communes_When_Listing_Then_CodesAndLabels()
    {
        var (api, recorder) = Create(_ => Json("""[{"code":"ABJ","label":"Abidjan"},{"code":"","label":"x"}]"""));

        var result = await api.ListCommunesAsync();

        recorder.Requests[0].RequestUri!.AbsolutePath.ShouldBe("/api/v1/directory/referentials/communes");
        result.Value.ShouldHaveSingleItem().ShouldBe(new CommuneModel("ABJ", "Abidjan"));
    }

    [Fact]
    public async Task Given_Deletion_When_Requesting_Then_EffectiveDateReturned()
    {
        var (api, recorder) = Create(_ => Json("""{"requestedAt":"2026-12-14T00:00:00Z","effectiveAt":"2027-01-13T00:00:00Z"}""", HttpStatusCode.Accepted));

        var result = await api.RequestAccountDeletionAsync();

        recorder.Requests[0].RequestUri!.AbsolutePath.ShouldBe("/api/v1/patients/me/deletion-request");
        result.Value!.EffectiveAt.ShouldBe(DateTimeOffset.Parse("2027-01-13T00:00:00Z"));
        recorder.Requests[0].Headers.Contains("Idempotency-Key").ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ActiveProfileWithAllMissingFieldsAndInsurance_When_Getting_Then_AllValuesConverted()
    {
        var (api, _) = Create(_ => Json("""{"status":"active","missingFields":["firstName","lastName","dateOfBirth","gender"],"coverages":[{"kind":"insurance","number":"9","insurerCode":"NSIA","validTo":"2027-03-04"}]}"""));

        var profile = (await api.GetProfileAsync()).Value!;

        profile.Status.ShouldBe(PatientStatuses.Active);
        profile.IsDeletionPending.ShouldBeFalse();
        profile.MissingFields.ShouldBe(["firstName", "lastName", "dateOfBirth", "gender"]);
        profile.Coverages.ShouldHaveSingleItem().ShouldBe(new CoverageModel("insurance", "9", "NSIA", new DateOnly(2027, 3, 4), false));
    }

    [Fact]
    public async Task Given_UnknownEnumValuesAndEmptyBody_When_Getting_Then_SafeDefaults()
    {
        var (api, _) = Create(_ => Json("""{"status":"other","missingFields":["unknown"],"coverages":[{"kind":"other"}]}"""));

        var profile = (await api.GetProfileAsync()).Value!;

        profile.Status.ShouldBeNull();
        profile.MissingFields.ShouldBeEmpty();
        profile.Coverages.ShouldHaveSingleItem().Kind.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task Given_FormWithUnknownCoverageKind_When_Saving_Then_KindOmitted()
    {
        var (api, recorder) = Create(_ => Json(ProfileJson));

        await api.SaveProfileAsync(new PatientProfileForm("A", "B", null, null, null, null, null, null, [new CoverageModel("none", "1", null, null, false)]));

        recorder.Bodies[0].ShouldNotContain("\"kind\"");
    }

    [Fact]
    public async Task Given_RequirementOfUnknownKind_When_Getting_Then_EmptyKind()
    {
        var (api, _) = Create(_ => Json("""{"items":[{"kind":"marketing","version":"v","required":false,"text":"t"}]}"""));

        var result = await api.GetConsentRequirementsAsync();

        result.Value.ShouldHaveSingleItem().Kind.ShouldBe(string.Empty);
    }
}
