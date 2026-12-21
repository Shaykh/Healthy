using Healthy.Directory.Domain;
using Shouldly;

namespace Healthy.Directory.Domain.Tests;

/// <summary>Calcul des lignes de <c>search_entries</c> (D3, RG-020, RG-025, RG-026) : qui apparaît dans l'annuaire, une ligne par site, tarif, CMU, disponibilité.</summary>
public sealed class SearchProjectionBuilderTests
{
    private static readonly DateTime T0 = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);
    private static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string> { ["pediatrie"] = "Pédiatrie", ["cardiologie"] = "Cardiologie" };

    private sealed class Scenario
    {
        public Establishment Establishment { get; } = PublishedEstablishment();
        public List<Site> Sites { get; } = [];
        public List<EstablishmentPractitioner> Members { get; } = [];
        public Dictionary<Guid, ProfessionalState> States { get; } = [];
        public Dictionary<Guid, PractitionerProfile> Profiles { get; } = [];
        public List<PublicAct> Acts { get; } = [];
        public List<PractitionerAvailability> Availabilities { get; } = [];
        public EstablishmentSettings? Settings { get; set; }
        public bool AcceptsCmu { get; set; }

        public Scenario WithSite(string commune = "yopougon", string? neighbourhood = "yopougon-niangon", double? lat = 5.33, double? lon = -4.08)
        {
            Sites.Add(Site.Create(Establishment.Id, "Site " + (Sites.Count + 1), commune, neighbourhood, "Rue 12", "Face a la pharmacie", lat, lon, "{\"monday\":[\"08:00-17:00\"]}").Value);
            return this;
        }

        public Guid WithPractitioner(string name = "Awa Konan", bool verified = true, string status = "active", bool withAct = true, int fee = 15000, string specialty = "pediatrie", string gender = "female")
        {
            var professionalId = Guid.NewGuid();
            Members.Add(EstablishmentPractitioner.Create(Guid.NewGuid(), Establishment.Id, professionalId, ["practitioner"], status, T0));
            States[professionalId] = ProfessionalState.Create(professionalId, verified ? ProfessionalState.VerifiedStatus : ProfessionalState.SuspendedStatus, T0);
            Profiles[professionalId] = PractitionerProfile.Create(professionalId, name, gender, "doctor", [specialty], "Bio", T0);
            if (withAct)
                Acts.Add(PublicAct.Create(Guid.NewGuid(), professionalId, Establishment.Id, "Consultation", 30, fee, 0, false, true, false, T0));
            return professionalId;
        }

        public IReadOnlyList<SearchEntry> Build() =>
            SearchProjectionBuilder.Build(new SearchProjectionInput(Establishment, Sites, Settings, Members, States, Profiles, Acts, Availabilities, AcceptsCmu, Labels), T0);
    }

    private static Establishment PublishedEstablishment()
    {
        var establishment = Establishment.Create("Clinique du Plateau", "clinic", null, null, "kc-owner").Value;
        establishment.Submit(true, true, T0).IsSuccess.ShouldBeTrue();
        establishment.Verify(T0).IsSuccess.ShouldBeTrue();
        establishment.RefreshPublication(1).ShouldBeTrue();
        return establishment;
    }

    [Fact]
    public void Given_VerifiedPractitionerWithAnActInPublishedEstablishment_When_Built_Then_ThereIsOneRowPerSiteForThePractitionerAndOneForTheEstablishment()
    {
        var scenario = new Scenario().WithSite().WithSite("cocody", "cocody-riviera-2");
        var professionalId = scenario.WithPractitioner();

        var entries = scenario.Build();

        entries.Count(e => e.Kind == SearchKinds.Professional && e.TargetId == professionalId).ShouldBe(2);
        entries.Count(e => e.Kind == SearchKinds.Establishment && e.TargetId == scenario.Establishment.Id).ShouldBe(2);
        entries.Select(e => (e.Kind, e.TargetId, e.SiteId)).Distinct().Count().ShouldBe(entries.Count);
        entries.ShouldAllBe(e => e.Published && e.Verified);
    }

    [Fact]
    public void Given_SuspendedPractitioner_When_Built_Then_HeHasNoRow()
    {
        var scenario = new Scenario().WithSite();
        var professionalId = scenario.WithPractitioner(verified: false);

        scenario.Build().ShouldNotContain(e => e.TargetId == professionalId);
    }

    [Fact]
    public void Given_PractitionerWithoutAnAct_When_Built_Then_HeHasNoRow()
    {
        var scenario = new Scenario().WithSite();
        var professionalId = scenario.WithPractitioner(withAct: false);

        scenario.Build().ShouldNotContain(e => e.TargetId == professionalId);
    }

    [Fact]
    public void Given_PractitionerWhoseOnlyActIsDeleted_When_Built_Then_HeHasNoRow()
    {
        var scenario = new Scenario().WithSite();
        var professionalId = scenario.WithPractitioner();
        scenario.Acts[0].Apply(scenario.Acts[0].ProfessionalId, "Consultation", 30, 15000, 0, false, true, deleted: true, T0.AddMinutes(1));

        scenario.Build().ShouldNotContain(e => e.TargetId == professionalId);
    }

    [Theory]
    [InlineData("invited")]
    [InlineData("revoked")]
    public void Given_PractitionerWhoseMembershipIsNotActive_When_Built_Then_HeHasNoRow(string status)
    {
        var scenario = new Scenario().WithSite();
        var professionalId = scenario.WithPractitioner(status: status);

        scenario.Build().ShouldNotContain(e => e.TargetId == professionalId);
    }

    [Fact]
    public void Given_PractitionerWithoutProfile_When_Built_Then_HeHasNoRow()
    {
        var scenario = new Scenario().WithSite();
        var professionalId = scenario.WithPractitioner();
        scenario.Profiles.Remove(professionalId);

        scenario.Build().ShouldNotContain(e => e.TargetId == professionalId);
    }

    [Fact]
    public void Given_SuspendedEstablishment_When_Built_Then_NothingIsPublished()
    {
        var scenario = new Scenario().WithSite();
        scenario.WithPractitioner();
        scenario.Establishment.Suspend("Audit", null, T0).IsSuccess.ShouldBeTrue();

        scenario.Build().ShouldBeEmpty();
    }

    [Fact]
    public void Given_EstablishmentWithoutSite_When_Built_Then_NothingIsPublished()
    {
        var scenario = new Scenario();
        scenario.WithPractitioner();

        scenario.Build().ShouldBeEmpty();
    }

    [Fact]
    public void Given_SeveralActs_When_Built_Then_TheFeeIsTheLowestOne()
    {
        var scenario = new Scenario().WithSite();
        var professionalId = scenario.WithPractitioner(fee: 20000);
        scenario.Acts.Add(PublicAct.Create(Guid.NewGuid(), professionalId, scenario.Establishment.Id, "Suivi", 15, 8000, 0, true, true, false, T0));

        var entries = scenario.Build();

        entries.Single(e => e.Kind == SearchKinds.Professional).FeeMinXof.ShouldBe(8000);
        entries.Single(e => e.Kind == SearchKinds.Establishment).FeeMinXof.ShouldBe(8000);
    }

    [Fact]
    public void Given_ConventionedEstablishment_When_Built_Then_AllItsRowsAcceptCmu()
    {
        var scenario = new Scenario { AcceptsCmu = true }.WithSite();
        scenario.WithPractitioner();

        scenario.Build().ShouldAllBe(e => e.AcceptsCmu);
    }

    [Fact]
    public void Given_AvailabilityOnASite_When_Built_Then_ThePractitionerRowCarriesItAndTheEstablishmentTakesTheEarliest()
    {
        var scenario = new Scenario().WithSite();
        var first = scenario.WithPractitioner("Awa Konan");
        var second = scenario.WithPractitioner("Yao Kone");
        scenario.Availabilities.Add(PractitionerAvailability.Create(first, scenario.Sites[0].Id, T0.AddDays(3), T0));
        scenario.Availabilities.Add(PractitionerAvailability.Create(second, scenario.Sites[0].Id, T0.AddDays(1), T0));

        var entries = scenario.Build();

        entries.Single(e => e.TargetId == first).NextAvailableAt.ShouldBe(T0.AddDays(3));
        entries.Single(e => e.Kind == SearchKinds.Establishment).NextAvailableAt.ShouldBe(T0.AddDays(1));
    }

    [Fact]
    public void Given_NoAvailability_When_Built_Then_NextAvailableAtIsNull()
    {
        var scenario = new Scenario().WithSite();
        scenario.WithPractitioner();

        scenario.Build().ShouldAllBe(e => e.NextAvailableAt == null);
    }

    [Fact]
    public void Given_Practitioner_When_Built_Then_TheSearchTextHasNoAccentAndCoversNameSpecialtyAndEstablishment()
    {
        var scenario = new Scenario().WithSite();
        scenario.WithPractitioner("Awa Koné");

        var entry = scenario.Build().Single(e => e.Kind == SearchKinds.Professional);

        entry.SearchText.ShouldBe("awa kone pediatrie clinique du plateau");
        entry.NameNormalized.ShouldBe("awa kone");
        entry.Modes.ShouldBe([SearchKinds.InPerson]);
        entry.SponsoredUntil.ShouldBeNull();
    }

    [Fact]
    public void Given_SameInput_When_BuiltTwice_Then_TheRowsAreIdentical()
    {
        var scenario = new Scenario().WithSite().WithSite("cocody", null, null, null);
        scenario.WithPractitioner();

        string Snapshot() => string.Join('|', scenario.Build().Select(e => $"{e.Kind}/{e.TargetId}/{e.SiteId}/{e.DisplayName}/{e.FeeMinXof}/{e.CommuneCode}/{e.Latitude}"));

        Snapshot().ShouldBe(Snapshot());
    }

    [Theory]
    [InlineData(true, 0, new[] { "on_site" })]
    [InlineData(false, 0, new string[0])]
    [InlineData(true, 30, new[] { "on_site", "online" })]
    public void Given_Settings_When_DerivingPaymentMeans_Then_OnSiteAndOnlineFollowThem(bool onSite, int depositPercent, string[] expected)
    {
        var current = EstablishmentSettings.CreateDefault(Guid.NewGuid(), T0);
        var next = EstablishmentSettings.CreateNext(current, 60, 2, 24, onSite, depositPercent, ["PT2H"], "kc", T0).Value;

        SearchProjectionBuilder.PaymentMeansOf(next).ShouldBe(expected);
    }
}
