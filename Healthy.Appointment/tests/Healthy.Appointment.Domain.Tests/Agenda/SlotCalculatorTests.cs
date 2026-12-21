using Healthy.Appointment.Domain.Agenda;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.Agenda;

/// <summary>Calcul des créneaux libres (D3, RG-030, RG-031, RG-048) : durée, pas, délai, horizon, fuseau, périodes occupées (CT-15-003, 005, 006).</summary>
public sealed class SlotCalculatorTests
{
    private static readonly Guid Professional = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly Guid Act30 = Guid.NewGuid();
    private static readonly Guid Act45 = Guid.NewGuid();
    private static readonly Guid Establishment = Guid.NewGuid();
    private static readonly TimeZoneInfo Abidjan = TimeZoneInfo.FindSystemTimeZoneById("Africa/Abidjan");

    // Lundi 2027-01-04 08:00 UTC = 08:00 à Abidjan (UTC+0).
    private static readonly DateTime Now = new(2027, 1, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Monday = new(2027, 1, 4, 0, 0, 0, DateTimeKind.Utc);

    private static AvailabilityRule Rule(int weekday = 1, string start = "08:00", string end = "12:00", bool online = true, DateOnly? from = null, DateOnly? to = null, params Guid[] acts) =>
        AvailabilityRule.Create(Establishment, Professional, Site, weekday, TimeOnly.Parse(start), TimeOnly.Parse(end), acts.Length == 0 ? [Act30, Act45] : acts, online, from, to).Value;

    private static IReadOnlyList<FreeSlot> Compute(IEnumerable<AvailabilityRule> rules, Guid act, int minutes, (DateTime, DateTime)[]? occupied = null,
        int horizon = 60, int notice = 2, DateTime? from = null, DateTime? to = null, bool onlineOnly = true, Guid? site = null) =>
        SlotCalculator.Compute(Professional, act, minutes, rules, occupied ?? [], horizon, notice, from ?? Monday, to ?? Monday.AddDays(1), Now, Abidjan, onlineOnly, site);

    [Fact]
    public void Given_ActOf30Minutes_When_Computing_Then_SlotsAreThirtyMinutesApartFromTheRuleStart()
    {
        var slots = Compute([Rule()], Act30, 30);

        slots.Count.ShouldBe(8);
        slots[0].Start.ShouldBe(new DateTime(2027, 1, 4, 8, 0, 0, DateTimeKind.Utc));
        slots[0].End.ShouldBe(new DateTime(2027, 1, 4, 8, 30, 0, DateTimeKind.Utc));
        slots[^1].End.ShouldBe(new DateTime(2027, 1, 4, 12, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_ActOf45MinutesOnTheSameRule_When_Computing_Then_SlotsAreFortyFiveMinutesAndTheLastOneFitsTheRule()
    {
        var slots = Compute([Rule()], Act45, 45);

        slots.Count.ShouldBe(5);
        slots.Select(s => (s.End - s.Start).TotalMinutes).ShouldAllBe(m => m == 45);
        slots[^1].End.ShouldBe(new DateTime(2027, 1, 4, 11, 45, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_NonOnlineRule_When_ComputingPublicSlots_Then_NoSlotIsProducedButTheAgendaViewKeepsThem()
    {
        var rules = new[] { Rule(online: false) };

        Compute(rules, Act30, 30).ShouldBeEmpty();
        Compute(rules, Act30, 30, onlineOnly: false).Count.ShouldBe(8);
    }

    [Fact]
    public void Given_ActNotOfferedByTheRule_When_Computing_Then_NoSlot()
    {
        Compute([Rule(acts: Act30)], Act45, 45).ShouldBeEmpty();
    }

    [Fact]
    public void Given_SlotInOneHourAndMinimumNoticeOfTwoHours_When_Computing_Then_ItIsAbsent_AndPresentWhenNoticeIsZero()
    {
        // « maintenant » = lundi 07:00 : le créneau de 08:00 est dans 1 heure.
        var now = new DateTime(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc);

        var withNotice = SlotCalculator.Compute(Professional, Act30, 30, [Rule()], [], 60, 2, Monday, Monday.AddDays(1), now, Abidjan);
        var withoutNotice = SlotCalculator.Compute(Professional, Act30, 30, [Rule()], [], 60, 0, Monday, Monday.AddDays(1), now, Abidjan);

        withNotice.First().Start.ShouldBe(new DateTime(2027, 1, 4, 9, 0, 0, DateTimeKind.Utc));
        withoutNotice.First().Start.ShouldBe(new DateTime(2027, 1, 4, 8, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_SlotBeyondTheHorizon_When_Computing_Then_ItIsAbsent()
    {
        // Horizon de 2 jours à partir du 1er janvier 08:00 : le lundi 4 janvier est hors horizon.
        Compute([Rule()], Act30, 30, horizon: 2).ShouldBeEmpty();
        Compute([Rule()], Act30, 30, horizon: 3).ShouldNotBeEmpty();
    }

    [Fact]
    public void Given_OccupiedPeriodOverlappingTwoSlots_When_Computing_Then_BothAreRemoved()
    {
        var occupied = new[] { (new DateTime(2027, 1, 4, 8, 15, 0, DateTimeKind.Utc), new DateTime(2027, 1, 4, 8, 45, 0, DateTimeKind.Utc)) };

        var slots = Compute([Rule()], Act30, 30, occupied);

        slots.Count.ShouldBe(6);
        slots.ShouldNotContain(s => s.Start == new DateTime(2027, 1, 4, 8, 0, 0, DateTimeKind.Utc));
        slots.ShouldNotContain(s => s.Start == new DateTime(2027, 1, 4, 8, 30, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_OccupiedPeriodTouchingASlot_When_Computing_Then_TheSlotIsKept()
    {
        var occupied = new[] { (new DateTime(2027, 1, 4, 8, 30, 0, DateTimeKind.Utc), new DateTime(2027, 1, 4, 9, 0, 0, DateTimeKind.Utc)) };

        var slots = Compute([Rule()], Act30, 30, occupied);

        slots.Count.ShouldBe(7);
        slots.ShouldContain(s => s.Start == new DateTime(2027, 1, 4, 8, 0, 0, DateTimeKind.Utc));
        slots.ShouldContain(s => s.Start == new DateTime(2027, 1, 4, 9, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_RuleOnAnotherWeekday_When_Computing_Then_NoSlotOnMonday()
    {
        Compute([Rule(weekday: 2)], Act30, 30).ShouldBeEmpty();
        Compute([Rule(weekday: 7)], Act30, 30, from: new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc), to: new DateTime(2027, 1, 11, 0, 0, 0, DateTimeKind.Utc)).ShouldNotBeEmpty();
    }

    [Fact]
    public void Given_RuleWithValidityWindow_When_Computing_Then_OnlyValidDaysProduceSlots()
    {
        var rule = Rule(from: new DateOnly(2027, 1, 11), to: new DateOnly(2027, 1, 11));

        Compute([rule], Act30, 30).ShouldBeEmpty();
        Compute([rule], Act30, 30, from: new DateTime(2027, 1, 11, 0, 0, 0, DateTimeKind.Utc), to: new DateTime(2027, 1, 12, 0, 0, 0, DateTimeKind.Utc)).ShouldNotBeEmpty();
        Compute([rule], Act30, 30, from: new DateTime(2027, 1, 18, 0, 0, 0, DateTimeKind.Utc), to: new DateTime(2027, 1, 19, 0, 0, 0, DateTimeKind.Utc)).ShouldBeEmpty();
    }

    [Fact]
    public void Given_SiteFilter_When_Computing_Then_OnlyThatSiteRemains()
    {
        Compute([Rule()], Act30, 30, site: Guid.NewGuid()).ShouldBeEmpty();
        Compute([Rule()], Act30, 30, site: Site).Count.ShouldBe(8);
    }

    [Fact]
    public void Given_SlotWindowNarrowerThanTheDay_When_Computing_Then_OnlySlotsStartingInsideAreReturned()
    {
        var slots = Compute([Rule()], Act30, 30, from: new DateTime(2027, 1, 4, 10, 0, 0, DateTimeKind.Utc), to: new DateTime(2027, 1, 4, 11, 0, 0, DateTimeKind.Utc));

        slots.Select(s => s.Start.Hour * 60 + s.Start.Minute).ShouldBe([600, 630]);
    }

    [Fact]
    public void Given_ATimeZoneWithAnOffset_When_Computing_Then_LocalHoursAreConvertedToUtc()
    {
        var plusOne = TimeZoneInfo.CreateCustomTimeZone("test+1", TimeSpan.FromHours(1), "test", "test");

        var slots = SlotCalculator.Compute(Professional, Act30, 30, [Rule()], [], 60, 2, Monday, Monday.AddDays(1), Now, plusOne);

        slots[0].Start.ShouldBe(new DateTime(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_TheSameInputs_When_ComputingTwice_Then_SlotIdsAreDeterministic()
    {
        var first = Compute([Rule()], Act30, 30);
        var second = Compute([Rule()], Act30, 30);

        first.Select(s => s.Id).ShouldBe(second.Select(s => s.Id));
        first.Select(s => s.Id).Distinct().Count().ShouldBe(first.Count);
    }

    [Fact]
    public void Given_NonPositiveDurationOrEmptyWindow_When_Computing_Then_Empty()
    {
        Compute([Rule()], Act30, 0).ShouldBeEmpty();
        SlotCalculator.Compute(Professional, Act30, 30, [Rule()], [], 60, 2, Monday, Monday, Now, Abidjan).ShouldBeEmpty();
    }
}
