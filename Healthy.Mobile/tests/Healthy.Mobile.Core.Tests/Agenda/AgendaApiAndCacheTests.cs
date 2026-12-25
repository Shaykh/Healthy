using System.Net;
using System.Text;
using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Directory;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Agenda;

/// <summary>Adaptateur de <c>getAgenda</c> sur le client Kiota généré et cache de l'agenda daté.</summary>
public class AgendaApiAndCacheTests
{
    private sealed class Recorder : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public Recorder(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(_respond(request));
        }
    }

    private sealed class MemoryStoreKv : IKeyValueStore
    {
        public Dictionary<string, string> Values { get; } = [];

        public string? Get(string key) => Values.GetValueOrDefault(key);

        public void Set(string key, string value) => Values[key] = value;

        public void Remove(string key) => Values.Remove(key);
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK, string mediaType = "application/json") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    private static (AgendaApi Api, Recorder Recorder) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var recorder = new Recorder(respond);
        return (new AgendaApi(HealthyApiClientFactory.Create(new HealthyApiOptions { BaseUrl = "http://gateway.test" }, recorder)), recorder);
    }

    private const string AgendaJson = """
        {"from":"2026-12-22T00:00:00Z","to":"2026-12-23T00:00:00Z",
         "availability":[{"ruleId":"11111111-1111-1111-1111-111111111111","professionalId":"22222222-2222-2222-2222-222222222222","siteId":"33333333-3333-3333-3333-333333333333","start":"2026-12-22T08:00:00Z","end":"2026-12-22T12:00:00Z","onlineBooking":false}],
         "blocks":[{"id":"44444444-4444-4444-4444-444444444444","professionalId":"22222222-2222-2222-2222-222222222222","from":"2026-12-22T14:00:00Z","to":"2026-12-22T16:00:00Z","reason":"Formation"}],
         "appointments":[{"id":"55555555-5555-5555-5555-555555555555","professionalId":"22222222-2222-2222-2222-222222222222","start":"2026-12-22T09:00:00Z","end":"2026-12-22T09:30:00Z","status":"confirmed"}]}
        """;

    [Fact]
    public async Task Given_AnAgenda_When_Reading_Then_AvailabilityBlocksAndAppointmentsAreConverted()
    {
        var professional = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var (api, recorder) = Create(_ => Json(AgendaJson));

        var result = await api.GetAgendaAsync(professional, new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero));

        result.IsSuccess.ShouldBeTrue();
        var items = result.Value!;
        items.Count.ShouldBe(3);
        items.Single(i => i.Kind == AgendaItemKind.Availability).OnlineBooking.ShouldBeFalse();
        items.Single(i => i.Kind == AgendaItemKind.Block).Label.ShouldBe("Formation");
        items.Single(i => i.Kind == AgendaItemKind.Appointment).Status.ShouldBe("confirmed");
        var uri = recorder.Requests.Single().RequestUri!;
        uri.AbsolutePath.ShouldBe("/api/v1/agenda");
        uri.Query.ShouldContain($"professionalIds={professional}");
        uri.Query.ShouldContain("view=");
    }

    [Fact]
    public async Task Given_AProblem_When_Reading_Then_TheStableCodeIsReturned()
    {
        var (api, _) = Create(_ => Json("{\"status\":403,\"code\":\"appointment.agenda_not_allowed\",\"title\":\"x\"}", HttpStatusCode.Forbidden, "application/problem+json"));

        var result = await api.GetAgendaAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));

        result.Problem!.Code.ShouldBe("appointment.agenda_not_allowed");
    }

    [Fact]
    public async Task Given_AgendaResources_When_ListingPractitioners_Then_TheRouteIsCalledWithTheFilterAndNamesAreConverted()
    {
        var professional = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var (api, recorder) = Create(_ => Json($$"""{"sites":[],"acts":[],"practitioners":[{"professionalId":"{{professional}}","displayName":"Dr Kouassi"}]}"""));

        var result = await api.ListPractitionersAsync(professional);

        result.IsSuccess.ShouldBeTrue();
        var practitioner = result.Value!.ShouldHaveSingleItem();
        practitioner.Id.ShouldBe(professional);
        practitioner.DisplayName.ShouldBe("Dr Kouassi");
        var uri = recorder.Requests.Single().RequestUri!;
        uri.AbsolutePath.ShouldBe("/api/v1/agenda/resources");
        uri.Query.ShouldContain($"professionalId={professional}");
    }

    [Fact]
    public async Task Given_AForbiddenRoute_When_ListingPractitioners_Then_TheStableCodeIsReturned()
    {
        var (api, _) = Create(_ => Json("{\"status\":403,\"code\":\"appointment.agenda_not_allowed\",\"title\":\"x\"}", HttpStatusCode.Forbidden, "application/problem+json"));

        (await api.ListPractitionersAsync()).Problem!.Code.ShouldBe("appointment.agenda_not_allowed");
    }

    [Fact]
    public async Task Given_AServerErrorWithoutProblem_When_Reading_Then_TheGenericCodeOfTheStatusIsReturned()
    {
        var (api, _) = Create(_ => Json("oops", HttpStatusCode.InternalServerError, "text/plain"));

        var agenda = await api.GetAgendaAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));
        var practitioners = await api.ListPractitionersAsync();

        agenda.Problem!.Status.ShouldBe(500);
        agenda.Problem.Code.ShouldBe(ApiProblemReader.GenericCodeFor(500));
        practitioners.Problem!.Status.ShouldBe(500);
        practitioners.Problem.Code.ShouldBe(ApiProblemReader.GenericCodeFor(500));
    }

    [Fact]
    public async Task Given_NoConnection_When_Reading_Then_ABadGatewayProblemIsReturnedForBothRoutes()
    {
        var (api, _) = Create(_ => throw new HttpRequestException("down"));

        var agenda = await api.GetAgendaAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));
        var practitioners = await api.ListPractitionersAsync();

        agenda.Problem!.Status.ShouldBe(502);
        practitioners.Problem!.Status.ShouldBe(502);
        agenda.Problem.IsConnectivity().ShouldBeTrue();
    }

    [Theory]
    [InlineData("pending_payment")]
    [InlineData("pending")]
    [InlineData("confirmed")]
    [InlineData("arrived")]
    [InlineData("in_consultation")]
    [InlineData("completed")]
    [InlineData("cancelled")]
    [InlineData("no_show")]
    [InlineData("expired")]
    public async Task Given_AnAppointmentOfEachStatus_When_Reading_Then_TheContractStatusNameIsKept(string status)
    {
        var body = $$"""{"appointments":[{"start":"2026-12-22T09:00:00Z","end":"2026-12-22T09:30:00Z","status":"{{status}}"}]}""";
        var (api, _) = Create(_ => Json(body));

        var result = await api.GetAgendaAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));

        result.Value!.ShouldHaveSingleItem().Status.ShouldBe(status);
    }

    [Fact]
    public void Given_ACorruptIndex_When_Saving_Then_TheIndexIsRebuilt()
    {
        var kv = new MemoryStoreKv();
        kv.Set("agenda.cache.index", "{ not json");
        var cache = new StoredAgendaCache(kv);
        var establishment = Guid.NewGuid();

        cache.Save(establishment, new CachedAgenda(new AgendaSnapshot(establishment, Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1), []), DateTimeOffset.UtcNow));
        cache.Clear();

        cache.Load(establishment).ShouldBeNull();
    }

    [Fact]
    public void Given_AnAgenda_When_Cached_Then_ItIsReadBackPerEstablishment()
    {
        var kv = new MemoryStoreKv();
        var cache = new StoredAgendaCache(kv);
        var establishment = Guid.NewGuid();
        var snapshot = new AgendaSnapshot(establishment, Guid.NewGuid(), new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero),
            [new AgendaItem(AgendaItemKind.Block, new DateTimeOffset(2026, 12, 22, 14, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 22, 16, 0, 0, TimeSpan.Zero), null, false, null, "Formation")]);

        cache.Save(establishment, new CachedAgenda(snapshot, new DateTimeOffset(2026, 12, 22, 9, 30, 0, TimeSpan.Zero)));

        var read = cache.Load(establishment)!;
        read.SavedAt.ShouldBe(new DateTimeOffset(2026, 12, 22, 9, 30, 0, TimeSpan.Zero));
        read.Snapshot.Items.Single().Label.ShouldBe("Formation");
        cache.Load(Guid.NewGuid()).ShouldBeNull();
    }

    [Fact]
    public void Given_ACorruptCache_When_Loading_Then_ItIsNoCache()
    {
        var kv = new MemoryStoreKv();
        var establishment = Guid.NewGuid();
        kv.Set(StoredAgendaCache.KeyFor(establishment), "{ not json");

        new StoredAgendaCache(kv).Load(establishment).ShouldBeNull();
    }

    [Fact]
    public void Given_ACache_When_Clearing_Then_EveryEstablishmentIsForgotten()
    {
        var kv = new MemoryStoreKv();
        var cache = new StoredAgendaCache(kv);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var snapshot = new AgendaSnapshot(first, Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1), []);
        cache.Save(first, new CachedAgenda(snapshot, DateTimeOffset.UtcNow));
        cache.Save(second, new CachedAgenda(snapshot, DateTimeOffset.UtcNow));

        cache.Clear();

        cache.Load(first).ShouldBeNull();
        cache.Load(second).ShouldBeNull();
    }
    [Fact]
    public async Task Given_AnAppointment_When_Read_Then_ItsCodeAndActAreKeptButNeitherPatientNorReason()
    {
        const string body = """
            {"appointments":[{"start":"2026-12-22T09:00:00Z","end":"2026-12-22T09:30:00Z","status":"cancelled","code":"RDV-7","actLabel":"Consultation",
            "patientId":"55555555-5555-5555-5555-555555555555","cancellationReason":"Secret"}]}
            """;
        var (api, _) = Create(_ => Json(body));

        var result = await api.GetAgendaAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));

        var item = result.Value!.ShouldHaveSingleItem();
        item.Code.ShouldBe("RDV-7");
        item.Label.ShouldBe("Consultation");
        var serialized = System.Text.Json.JsonSerializer.Serialize(item);
        serialized.ShouldNotContain("55555555");
        serialized.ShouldNotContain("Secret");
    }

}
