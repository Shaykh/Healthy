using System.Net;
using System.Text;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Appointments;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Adaptateur des créneaux publics sur le client Kiota généré : chemin, paramètres, conversion, erreurs problem+json.</summary>
public class AvailabilityApiTests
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

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK, string mediaType = "application/json") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    private static (AvailabilityApi Api, Recorder Recorder) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var recorder = new Recorder(respond);
        return (new AvailabilityApi(HealthyApiClientFactory.Create(new HealthyApiOptions { BaseUrl = "http://gateway.test" }, recorder)), recorder);
    }

    [Fact]
    public async Task Given_FreeSlots_When_Listing_Then_TheQueryCarriesTheCriteriaAndOnlyFreeSlotsAreKept()
    {
        var professional = Guid.NewGuid();
        var act = Guid.NewGuid();
        var site = Guid.NewGuid();
        var body = $$"""
            [{"id":"11111111-1111-1111-1111-111111111111","professionalId":"{{professional}}","actId":"{{act}}","siteId":"{{site}}","start":"2026-12-22T09:00:00Z","end":"2026-12-22T09:30:00Z","state":"free"},
             {"id":"22222222-2222-2222-2222-222222222222","professionalId":"{{professional}}","actId":"{{act}}","siteId":"{{site}}","start":"2026-12-22T10:00:00Z","end":"2026-12-22T10:30:00Z","state":"booked"}]
            """;
        var (api, recorder) = Create(_ => Json(body));

        var result = await api.ListSlotsAsync(professional, act, site, new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 29, 0, 0, 0, TimeSpan.Zero));

        result.IsSuccess.ShouldBeTrue();
        result.Value!.ShouldHaveSingleItem().Start.ShouldBe(new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));
        var uri = recorder.Requests.Single().RequestUri!;
        uri.AbsolutePath.ShouldBe("/api/v1/slots");
        uri.Query.ShouldContain($"professionalId={professional}");
        uri.Query.ShouldContain($"actId={act}");
        uri.Query.ShouldContain($"siteId={site}");
        uri.Query.ShouldContain("from=");
        uri.Query.ShouldContain("to=");
    }

    [Fact]
    public async Task Given_NoSite_When_Listing_Then_TheSiteIsNotSent()
    {
        var (api, recorder) = Create(_ => Json("[]"));

        await api.ListSlotsAsync(Guid.NewGuid(), Guid.NewGuid(), null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(3));

        recorder.Requests.Single().RequestUri!.Query.ShouldNotContain("siteId");
    }

    [Fact]
    public async Task Given_AProblem_When_Listing_Then_TheStableCodeIsReturned()
    {
        var (api, _) = Create(_ => Json("{\"status\":400,\"code\":\"appointment.invalid_slot_query\",\"title\":\"x\"}", HttpStatusCode.BadRequest, "application/problem+json"));

        var result = await api.ListSlotsAsync(Guid.NewGuid(), Guid.NewGuid(), null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(3));

        result.IsSuccess.ShouldBeFalse();
        result.Problem!.Code.ShouldBe("appointment.invalid_slot_query");
    }

    [Fact]
    public async Task Given_TheServerIsUnreachable_When_Listing_Then_ItIsAConnectivityProblem()
    {
        var recorder = new Recorder(_ => throw new HttpRequestException("down"));
        var api = new AvailabilityApi(HealthyApiClientFactory.Create(new HealthyApiOptions { BaseUrl = "http://gateway.test" }, recorder));

        var result = await api.ListSlotsAsync(Guid.NewGuid(), Guid.NewGuid(), null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(3));

        result.Problem!.Status.ShouldBe(502);
    }
}
