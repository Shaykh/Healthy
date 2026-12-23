using Healthy.Appointment.Domain.Agenda;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.Agenda;

/// <summary>Plages, chevauchement (RG-033), périodes occupées, identifiant déterministe et projections (CT-15-001, 004, 008, 014).</summary>
public sealed class AgendaDomainTests
{
    private static readonly Guid Establishment = Guid.NewGuid();
    private static readonly Guid Professional = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly Guid Act = Guid.NewGuid();

    private static AvailabilityWindow Window(int weekday, string start, string end, DateOnly? from = null, DateOnly? to = null) =>
        new(Professional, Guid.NewGuid(), weekday, TimeOnly.Parse(start), TimeOnly.Parse(end), from, to);

    [Theory]
    [InlineData("11:00", "13:00", true)]   // chevauchement : lundi 8 h - 12 h au cabinet, 11 h - 13 h à la clinique
    [InlineData("12:00", "14:00", false)]  // plages adjacentes
    [InlineData("07:00", "08:00", false)]
    [InlineData("09:00", "10:00", true)]   // incluse
    [InlineData("07:00", "13:00", true)]   // englobante
    public void Given_AWindowMondayEightToTwelve_When_CheckingACandidate_Then_OnlyOverlappingHoursConflict(string start, string end, bool expected)
    {
        Window(1, "08:00", "12:00").Overlaps(1, TimeOnly.Parse(start), TimeOnly.Parse(end), null, null).ShouldBe(expected);
    }

    [Fact]
    public void Given_AWindowOfAnotherWeekday_When_CheckingACandidate_Then_NoConflict()
    {
        Window(2, "08:00", "12:00").Overlaps(1, new TimeOnly(8, 0), new TimeOnly(12, 0), null, null).ShouldBeFalse();
    }

    [Fact]
    public void Given_DisjointValidityPeriods_When_CheckingACandidate_Then_NoConflict_AndOverlappingOnesConflict()
    {
        var window = Window(1, "08:00", "12:00", new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31));

        window.Overlaps(1, new TimeOnly(8, 0), new TimeOnly(12, 0), new DateOnly(2027, 2, 1), null).ShouldBeFalse();
        window.Overlaps(1, new TimeOnly(8, 0), new TimeOnly(12, 0), new DateOnly(2027, 1, 31), null).ShouldBeTrue();
        window.Overlaps(1, new TimeOnly(8, 0), new TimeOnly(12, 0), null, new DateOnly(2026, 12, 31)).ShouldBeFalse();
        window.Overlaps(1, new TimeOnly(8, 0), new TimeOnly(12, 0), null, null).ShouldBeTrue();
    }

    [Theory]
    [InlineData(0, "08:00", "12:00", false)]
    [InlineData(8, "08:00", "12:00", false)]
    [InlineData(1, "12:00", "08:00", false)]
    [InlineData(1, "08:00", "08:00", false)]
    [InlineData(7, "08:00", "12:00", true)]
    public void Given_RuleInputs_When_Creating_Then_OnlyValidShapesAreAccepted(int weekday, string start, string end, bool valid)
    {
        var result = AvailabilityRule.Create(Establishment, Professional, Site, weekday, TimeOnly.Parse(start), TimeOnly.Parse(end), [Act], true, null, null);

        result.IsSuccess.ShouldBe(valid);
        if (!valid)
            result.Error.Code.ShouldBe("appointment.invalid_availability_rule");
    }

    [Fact]
    public void Given_NoActOrInvertedValidity_When_Creating_Then_InvalidRule()
    {
        AvailabilityRule.Create(Establishment, Professional, Site, 1, new TimeOnly(8, 0), new TimeOnly(9, 0), [], true, null, null).Error.Code.ShouldBe("appointment.invalid_availability_rule");
        AvailabilityRule.Create(Establishment, Professional, Site, 1, new TimeOnly(8, 0), new TimeOnly(9, 0), [Act], true, new DateOnly(2027, 2, 1), new DateOnly(2027, 1, 1)).Error.Code.ShouldBe("appointment.invalid_availability_rule");
    }

    [Fact]
    public void Given_ARule_When_Updating_Then_ContentChangesAndProfessionalStays()
    {
        var rule = AvailabilityRule.Create(Establishment, Professional, Site, 1, new TimeOnly(8, 0), new TimeOnly(12, 0), [Act, Act], true, null, null).Value;
        rule.ActIds.Count.ShouldBe(1);

        rule.Update(Site, 2, new TimeOnly(9, 0), new TimeOnly(10, 0), [Act], false, null, null).IsSuccess.ShouldBeTrue();

        rule.Weekday.ShouldBe(2);
        rule.OnlineBooking.ShouldBeFalse();
        rule.ProfessionalId.ShouldBe(Professional);
    }

    [Fact]
    public void Given_ConflictsError_When_Building_Then_ItCarriesNoEstablishmentIdentity()
    {
        var error = AgendaErrors.AvailabilityOverlap([new AvailabilityConflict(1, new TimeOnly(8, 0), new TimeOnly(12, 0), false)]);

        error.Code.ShouldBe("appointment.availability_overlap");
        error.Extensions.ShouldContainKey("conflicts");
        System.Text.Json.JsonSerializer.Serialize(error.Extensions["conflicts"]).ShouldBe("[{\"weekday\":1,\"startTime\":\"08:00\",\"endTime\":\"12:00\",\"sameEstablishment\":false}]");
    }

    [Fact]
    public void Given_BlockPeriods_When_Creating_Then_ToMustFollowFrom()
    {
        var from = new DateTime(2027, 1, 4, 8, 0, 0, DateTimeKind.Utc);

        OccupiedSlot.CreateBlock(Establishment, Professional, from, from, null).Error.Code.ShouldBe("appointment.invalid_block");
        var block = OccupiedSlot.CreateBlock(Establishment, Professional, from, from.AddHours(2), "  Congrès ").Value;
        block.State.ShouldBe(OccupiedSlot.BlockedState);
        block.Reason.ShouldBe("Congrès");
        block.Overlaps(from.AddHours(1), from.AddHours(3)).ShouldBeTrue();
        block.Overlaps(from.AddHours(2), from.AddHours(3)).ShouldBeFalse();
    }

    [Fact]
    public void Given_TheSameKey_When_ComputingSlotIds_Then_TheIdIsStable_AndVersion5()
    {
        var start = new DateTime(2027, 1, 4, 8, 0, 0, DateTimeKind.Utc);

        var id = SlotId.Create(Professional, Site, Act, start);

        id.ShouldBe(SlotId.Create(Professional, Site, Act, start));
        id.ShouldNotBe(SlotId.Create(Professional, Site, Act, start.AddMinutes(30)));
        id.ShouldNotBe(SlotId.Create(Professional, Guid.NewGuid(), Act, start));
        id.ToString()[14].ShouldBe('5');
        "89ab".ShouldContain(id.ToString()[19]);
    }

    [Fact]
    public void Given_OlderEvents_When_ApplyingProjections_Then_TheyAreIgnored()
    {
        var t0 = new DateTime(2027, 1, 1, 8, 0, 0, DateTimeKind.Utc);
        var act = AgendaAct.Create(Act, Establishment, Professional, "Consultation", 30, true, false, t0);
        act.Apply(Professional, "Ancien", 99, false, true, t0.AddMinutes(-1)).ShouldBeFalse();
        act.Apply(Professional, "Consultation", 45, true, false, t0.AddMinutes(1)).ShouldBeTrue();
        act.DurationMinutes.ShouldBe(45);

        var site = AgendaSite.Create(Site, Establishment, "Cabinet", true, t0);
        site.Apply("Cabinet", false, t0.AddMinutes(-1)).ShouldBeFalse();
        site.Apply("Cabinet", false, t0.AddMinutes(1)).ShouldBeTrue();
        site.Active.ShouldBeFalse();

        var settings = BookingSettings.Create(Establishment, 60, 2, 2);
        settings.Apply(10, 0, 1).ShouldBeFalse();
        settings.Apply(90, 4, 3).ShouldBeTrue();
        settings.BookingHorizonDays.ShouldBe(90);

        var membership = AgendaPractitioner.Create(Guid.NewGuid(), Establishment, Professional, ["practitioner"], "active", t0);
        membership.IsActivePractitioner.ShouldBeTrue();
        membership.Apply(Professional, ["practitioner"], "revoked", t0.AddMinutes(-5)).ShouldBeFalse();
        membership.Apply(Professional, ["practitioner"], "revoked", t0.AddMinutes(5)).ShouldBeTrue();
        membership.IsActivePractitioner.ShouldBeFalse();
    }

    [Fact]
    public void Given_ASuspendedProfessional_When_CheckingAtDifferentTimes_Then_TheSuspensionEndsAtItsTerm()
    {
        var now = new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc);
        var state = ProfessionalState.Create(Professional);
        state.IsSuspendedAt(now).ShouldBeFalse();

        state.ApplySuspension(now.AddDays(5), now).ShouldBeTrue();
        state.IsSuspendedAt(now.AddDays(1)).ShouldBeTrue();
        state.IsSuspendedAt(now.AddDays(6)).ShouldBeFalse();
        state.ApplySuspension(null, now.AddMinutes(-1)).ShouldBeFalse();
        state.ApplySuspension(null, now.AddMinutes(1)).ShouldBeTrue();
        state.IsSuspendedAt(now.AddYears(5)).ShouldBeTrue();
        state.ApplyProfile("Dr Test", now).ShouldBeTrue();
        state.DisplayName.ShouldBe("Dr Test");
    }

    [Fact]
    public void Given_TooLongReason_When_CreatingABlock_Then_InvalidBlock()
    {
        var from = new DateTime(2026, 12, 21, 8, 0, 0, DateTimeKind.Utc);

        OccupiedSlot.CreateBlock(Establishment, Professional, from, from.AddHours(2), new string('x', 501)).Error.Code.ShouldBe("appointment.invalid_block");
        OccupiedSlot.CreateBlock(Establishment, Professional, from, from.AddHours(2), "  " + new string('x', 500) + "  ").IsSuccess.ShouldBeTrue();
    }
}
