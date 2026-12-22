using Healthy.Appointment.Domain.Agenda;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.Agenda;

/// <summary>Déroulé des plages en occurrences datées de l'agenda (D7, RG-048) : jour local, validité, plages non réservables conservées.</summary>
public sealed class AgendaOccurrenceTests
{
    private static readonly Guid Professional = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly Guid Act = Guid.NewGuid();
    private static readonly Guid Establishment = Guid.NewGuid();
    private static readonly TimeZoneInfo Abidjan = TimeZoneInfo.FindSystemTimeZoneById("Africa/Abidjan");
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    // Lundi 2026-12-21.
    private static readonly DateTime Monday = new(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);

    private static AvailabilityRule Rule(int weekday, string start, string end, bool online = true, DateOnly? from = null, DateOnly? to = null) =>
        AvailabilityRule.Create(Establishment, Professional, Site, weekday, TimeOnly.Parse(start), TimeOnly.Parse(end), [Act], online, from, to).Value;

    [Fact]
    public void Given_MondayRule_When_ExpandingAWeek_Then_OneOccurrenceOnTheMondayOnly()
    {
        var rule = Rule(1, "08:00", "12:00");

        var occurrences = AgendaOccurrence.Expand([rule], Monday, Monday.AddDays(7), Abidjan);

        occurrences.Count.ShouldBe(1);
        occurrences[0].Start.ShouldBe(new DateTime(2026, 12, 21, 8, 0, 0, DateTimeKind.Utc));
        occurrences[0].End.ShouldBe(new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc));
        occurrences[0].RuleId.ShouldBe(rule.Id);
    }

    [Fact]
    public void Given_RuleNotBookableOnline_When_Expanding_Then_ItIsKeptAndFlagged()
    {
        var occurrences = AgendaOccurrence.Expand([Rule(1, "14:00", "18:00", online: false)], Monday, Monday.AddDays(1), Abidjan);

        occurrences.Single().OnlineBooking.ShouldBeFalse();
    }

    [Fact]
    public void Given_RuleValidFromTheSecondMonday_When_ExpandingThreeWeeks_Then_FirstWeekIsSkipped()
    {
        var rule = Rule(1, "08:00", "12:00", from: new DateOnly(2026, 12, 28));

        var occurrences = AgendaOccurrence.Expand([rule], Monday, Monday.AddDays(21), Abidjan);

        occurrences.Select(o => o.Start.Day).ShouldBe([28, 4]);
    }

    [Fact]
    public void Given_RuleEndingBeforeTheWindow_When_Expanding_Then_NothingIsReturned()
    {
        var rule = Rule(1, "08:00", "12:00", to: new DateOnly(2026, 12, 14));

        AgendaOccurrence.Expand([rule], Monday, Monday.AddDays(7), Abidjan).ShouldBeEmpty();
    }

    [Fact]
    public void Given_Sunday_When_ExpandingAndSundayRuleIsSeven_Then_ItIsFound()
    {
        var occurrences = AgendaOccurrence.Expand([Rule(7, "09:00", "10:00")], Monday, Monday.AddDays(7), Abidjan);

        occurrences.Single().Start.ShouldBe(new DateTime(2026, 12, 27, 9, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_ParisTimeZone_When_Expanding_Then_LocalHoursAreConvertedToUtc()
    {
        var occurrences = AgendaOccurrence.Expand([Rule(1, "08:00", "12:00")], Monday, Monday.AddDays(1), Paris);

        occurrences.Single().Start.ShouldBe(new DateTime(2026, 12, 21, 7, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_WindowStartingInsideTheOccurrence_When_Expanding_Then_TheOverlappingOccurrenceIsKept()
    {
        var occurrences = AgendaOccurrence.Expand([Rule(1, "08:00", "12:00")], Monday.AddHours(10), Monday.AddHours(11), Abidjan);

        occurrences.Count.ShouldBe(1);
    }

    [Fact]
    public void Given_EmptyOrInvertedWindow_When_Expanding_Then_Nothing()
    {
        AgendaOccurrence.Expand([Rule(1, "08:00", "12:00")], Monday, Monday, Abidjan).ShouldBeEmpty();
        AgendaOccurrence.Expand([Rule(1, "08:00", "12:00")], Monday.AddDays(1), Monday, Abidjan).ShouldBeEmpty();
    }
}
