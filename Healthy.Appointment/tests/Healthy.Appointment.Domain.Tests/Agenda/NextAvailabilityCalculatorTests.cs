using Healthy.Appointment.Domain.Agenda;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.Agenda;

/// <summary>Première disponibilité réservable en ligne par site (D8) : actes, plages en ligne, délai minimal, horizon, périodes occupées.</summary>
public sealed class NextAvailabilityCalculatorTests
{
    private static readonly Guid Professional = Guid.NewGuid();
    private static readonly Guid Establishment = Guid.NewGuid();
    private static readonly Guid SiteA = Guid.NewGuid();
    private static readonly Guid SiteB = Guid.NewGuid();
    private static readonly TimeZoneInfo Abidjan = TimeZoneInfo.FindSystemTimeZoneById("Africa/Abidjan");

    // Lundi 2026-12-14 06:00 UTC.
    private static readonly DateTime Now = new(2026, 12, 14, 6, 0, 0, DateTimeKind.Utc);

    private static AgendaAct Act(int minutes = 30, bool online = true, bool deleted = false) =>
        AgendaAct.Create(Guid.NewGuid(), Establishment, Professional, "Consultation", minutes, online, deleted, Now);

    private static AvailabilityRule Rule(Guid site, AgendaAct act, int weekday, string start, string end, bool online = true) =>
        AvailabilityRule.Create(Establishment, Professional, site, weekday, TimeOnly.Parse(start), TimeOnly.Parse(end), [act.Id], online, null, null).Value;

    private static IReadOnlyDictionary<Guid, DateTime> First(AgendaAct[] acts, AvailabilityRule[] rules, (DateTime, DateTime)[]? occupied = null, int horizon = 60, int notice = 2) =>
        NextAvailabilityCalculator.FirstPerSite(Professional, acts, rules, occupied ?? [], horizon, notice, Now, Abidjan);

    [Fact]
    public void Given_MondayRuleAfterTheNotice_When_Computing_Then_TheFirstSlotOfTheDayIsReturned()
    {
        var act = Act();

        var result = First([act], [Rule(SiteA, act, 1, "09:00", "12:00")]);

        result[SiteA].ShouldBe(new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_RuleInsideTheMinimumNotice_When_Computing_Then_TheNextSlotAfterTheNoticeIsReturned()
    {
        var act = Act();

        var result = First([act], [Rule(SiteA, act, 1, "06:00", "12:00")], notice: 2);

        result[SiteA].ShouldBe(new DateTime(2026, 12, 14, 8, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_FirstSlotsOccupied_When_Computing_Then_TheFirstFreeOneIsReturned()
    {
        var act = Act();
        var occupied = new[] { (new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc)) };

        var result = First([act], [Rule(SiteA, act, 1, "09:00", "12:00")], occupied);

        result[SiteA].ShouldBe(new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_TwoSites_When_Computing_Then_EachSiteHasItsOwnValue()
    {
        var act = Act();

        var result = First([act], [Rule(SiteA, act, 3, "08:00", "09:00"), Rule(SiteB, act, 5, "10:00", "11:00")]);

        result[SiteA].ShouldBe(new DateTime(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc));
        result[SiteB].ShouldBe(new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_RuleNotBookableOnline_When_Computing_Then_NoValueForItsSite()
    {
        var act = Act();

        First([act], [Rule(SiteA, act, 1, "09:00", "12:00", online: false)]).ShouldBeEmpty();
    }

    [Fact]
    public void Given_ActNotBookableOnlineOrDeleted_When_Computing_Then_NoValue()
    {
        var hidden = Act(online: false);
        var deleted = Act(deleted: true);

        First([hidden], [Rule(SiteA, hidden, 1, "09:00", "12:00")]).ShouldBeEmpty();
        First([deleted], [Rule(SiteA, deleted, 1, "09:00", "12:00")]).ShouldBeEmpty();
    }

    [Fact]
    public void Given_RuleBeyondTheHorizon_When_Computing_Then_NoValue()
    {
        var act = Act();
        var rule = AvailabilityRule.Create(Establishment, Professional, SiteA, 1, new TimeOnly(9, 0), new TimeOnly(12, 0), [act.Id], true, new DateOnly(2027, 3, 1), null).Value;

        First([act], [rule], horizon: 30).ShouldBeEmpty();
    }

    [Fact]
    public void Given_RuleBecomingValidInThreeWeeks_When_Computing_Then_TheLaterWindowIsSearched()
    {
        var act = Act();
        var rule = AvailabilityRule.Create(Establishment, Professional, SiteA, 1, new TimeOnly(9, 0), new TimeOnly(12, 0), [act.Id], true, new DateOnly(2027, 1, 4), null).Value;

        var result = First([act], [rule]);

        result[SiteA].ShouldBe(new DateTime(2027, 1, 4, 9, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_TwoActs_When_Computing_Then_TheEarliestSlotOfAnyActWins()
    {
        var long45 = Act(45);
        var short30 = Act(30);
        var rules = new[] { Rule(SiteA, long45, 1, "09:00", "12:00"), Rule(SiteA, short30, 2, "08:00", "09:00") };

        var result = First([long45, short30], rules);

        result[SiteA].ShouldBe(new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc));
    }
}
