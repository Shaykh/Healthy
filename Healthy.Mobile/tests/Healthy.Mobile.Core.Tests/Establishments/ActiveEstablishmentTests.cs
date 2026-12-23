using System.Net;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Establishments;
using Healthy.Mobile.Core.Tests.Authentication;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Establishments;

/// <summary>Établissement actif de Seneya Pro (D12) : choix parmi le claim <c>establishments</c>, mémorisation, en-tête <c>X-Establishment-Id</c> sur chaque appel.</summary>
public class ActiveEstablishmentTests
{
    internal static readonly Guid Clinic = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    internal static readonly Guid Office = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    internal static readonly Guid ProfessionalId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    internal sealed class MemoryStore : IActiveEstablishmentStore
    {
        public Guid? Value { get; set; }

        public Guid? Load() => Value;

        public void Save(Guid establishmentId) => Value = establishmentId;

        public void Clear() => Value = null;
    }

    internal sealed class Tokens : IAccessTokenSource
    {
        public string? AccessToken { get; set; }

        public DateTimeOffset? AccessTokenExpiresAt => null;

        public Task<bool> RefreshAccessTokenAsync(string? staleAccessToken, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    internal static string TokenFor(params (Guid Id, string[] Roles)[] memberships)
    {
        var items = string.Join(",", memberships.Select(m => $"{{\"id\":\"{m.Id}\",\"roles\":[{string.Join(",", m.Roles.Select(r => $"\"{r}\""))}]}}"));
        return JwtClaimsTests.Token($"{{\"professional_id\":\"{ProfessionalId}\",\"establishments\":[{items}]}}");
    }

    private static (ActiveEstablishmentService Service, MemoryStore Store, Tokens Tokens) Create(string? token, Guid? stored = null)
    {
        var store = new MemoryStore { Value = stored };
        var tokens = new Tokens { AccessToken = token };
        return (new ActiveEstablishmentService(tokens, store), store, tokens);
    }

    [Fact]
    public void Given_TwoEstablishmentsInTheClaim_When_ReadingMemberships_Then_BothAreListedWithTheirRoles()
    {
        var (service, _, _) = Create(TokenFor((Clinic, ["practitioner"]), (Office, ["secretary", "reception"])));

        service.Memberships.Select(m => m.Id).ShouldBe([Clinic, Office]);
        service.Memberships[1].Roles.ShouldBe(["secretary", "reception"]);
        service.ProfessionalId.ShouldBe(ProfessionalId);
    }

    [Fact]
    public void Given_TwoEstablishmentsAndNoChoice_When_ReadingCurrent_Then_NoneIsActive()
    {
        var (service, _, _) = Create(TokenFor((Clinic, ["practitioner"]), (Office, ["practitioner"])));

        service.CurrentId.ShouldBeNull();
        service.Current.ShouldBeNull();
    }

    [Fact]
    public void Given_ASingleEstablishment_When_ReadingCurrent_Then_ItIsActiveWithoutAChoice()
    {
        var (service, _, _) = Create(TokenFor((Clinic, ["practitioner"])));

        service.CurrentId.ShouldBe(Clinic);
    }

    [Fact]
    public void Given_AMemberEstablishment_When_Selecting_Then_ItIsActiveAndRemembered()
    {
        var (service, store, _) = Create(TokenFor((Clinic, ["practitioner"]), (Office, ["secretary"])));

        service.Select(Office).ShouldBeTrue();

        service.CurrentId.ShouldBe(Office);
        store.Value.ShouldBe(Office);
        service.CanChoosePractitioner.ShouldBeTrue();
    }

    [Fact]
    public void Given_AnEstablishmentOutsideTheClaim_When_Selecting_Then_ItIsRefusedAndNothingIsRemembered()
    {
        var (service, store, _) = Create(TokenFor((Clinic, ["practitioner"]), (Office, ["secretary"])));

        service.Select(Guid.NewGuid()).ShouldBeFalse();

        store.Value.ShouldBeNull();
    }

    [Fact]
    public void Given_ARememberedChoice_When_TheAppRestarts_Then_ItIsRestored()
    {
        var (service, _, _) = Create(TokenFor((Clinic, ["practitioner"]), (Office, ["secretary"])), stored: Office);

        service.CurrentId.ShouldBe(Office);
    }

    [Fact]
    public void Given_ARememberedEstablishmentNoLongerInTheClaim_When_ReadingCurrent_Then_ItIsIgnored()
    {
        var (service, _, _) = Create(TokenFor((Clinic, ["practitioner"]), (Office, ["secretary"])), stored: Guid.NewGuid());

        service.CurrentId.ShouldBeNull();
    }

    [Theory]
    [InlineData("practitioner", false)]
    [InlineData("replacement", false)]
    [InlineData("secretary", true)]
    [InlineData("reception", true)]
    [InlineData("establishment_admin", true)]
    public void Given_TheRoleInTheActiveEstablishment_When_AskingToChooseAPractitioner_Then_OnlyStaffRolesMay(string role, bool expected)
    {
        var (service, _, _) = Create(TokenFor((Clinic, [role])));

        service.CanChoosePractitioner.ShouldBe(expected);
    }

    [Fact]
    public void Given_NoToken_When_ReadingMemberships_Then_EmptyAndNoEstablishment()
    {
        var (service, _, _) = Create(null);

        service.Memberships.ShouldBeEmpty();
        service.CurrentId.ShouldBeNull();
        service.ProfessionalId.ShouldBeNull();
        service.Select(Clinic).ShouldBeFalse();
    }

    [Fact]
    public void Given_AClaimCarriedAsAJsonString_When_ReadingMemberships_Then_ItIsParsedToo()
    {
        var token = JwtClaimsTests.Token($"{{\"establishments\":\"[{{\\\"id\\\":\\\"{Clinic}\\\",\\\"roles\\\":[\\\"secretary\\\"]}}]\"}}");
        var (service, _, _) = Create(token);

        service.Memberships.ShouldHaveSingleItem().Id.ShouldBe(Clinic);
    }

    [Fact]
    public void Given_AnUnreadableClaim_When_ReadingMemberships_Then_NoMembership()
    {
        var (service, _, _) = Create(JwtClaimsTests.Token("{\"establishments\":\"not json\"}"));

        service.Memberships.ShouldBeEmpty();
    }

    [Fact]
    public void Given_ASelection_When_Clearing_Then_ItIsForgotten()
    {
        var (service, store, _) = Create(TokenFor((Clinic, ["practitioner"]), (Office, ["secretary"])), stored: Office);

        service.Clear();

        store.Value.ShouldBeNull();
    }

    private sealed class Capture : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    [Fact]
    public async Task Given_AnActiveEstablishment_When_CallingTheApi_Then_EveryRequestCarriesTheHeader()
    {
        var (service, _, _) = Create(TokenFor((Clinic, ["practitioner"]), (Office, ["secretary"])), stored: Office);
        var capture = new Capture();
        using var client = new HttpClient(new ActiveEstablishmentHandler(service) { InnerHandler = capture });

        await client.GetAsync("http://gateway.test/api/v1/agenda");
        await client.GetAsync("http://gateway.test/api/v1/agenda?x=1");

        capture.Requests.Count.ShouldBe(2);
        capture.Requests.ShouldAllBe(r => r.Headers.GetValues("X-Establishment-Id").Single() == Office.ToString());
    }

    [Fact]
    public async Task Given_NoActiveEstablishment_When_CallingTheApi_Then_NoHeaderIsSent()
    {
        var (service, _, _) = Create(TokenFor((Clinic, ["practitioner"]), (Office, ["secretary"])));
        var capture = new Capture();
        using var client = new HttpClient(new ActiveEstablishmentHandler(service) { InnerHandler = capture });

        await client.GetAsync("http://gateway.test/api/v1/agenda");

        capture.Requests.Single().Headers.Contains("X-Establishment-Id").ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AHeaderAlreadySet_When_CallingTheApi_Then_ItIsNotOverwritten()
    {
        var (service, _, _) = Create(TokenFor((Clinic, ["practitioner"])));
        var capture = new Capture();
        using var client = new HttpClient(new ActiveEstablishmentHandler(service) { InnerHandler = capture });
        var request = new HttpRequestMessage(HttpMethod.Get, "http://gateway.test/x");
        request.Headers.Add("X-Establishment-Id", Office.ToString());

        await client.SendAsync(request);

        capture.Requests.Single().Headers.GetValues("X-Establishment-Id").Single().ShouldBe(Office.ToString());
    }
}
