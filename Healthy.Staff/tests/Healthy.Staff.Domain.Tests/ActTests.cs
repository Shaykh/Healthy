using Shouldly;

namespace Healthy.Staff.Domain.Tests;

/// <summary>RG-018 : tarifs en XOF entiers, durée de 5 à 240 minutes, multiple de 5.</summary>
public sealed class ActTests
{
    private static readonly Guid Establishment = Guid.NewGuid();
    private static readonly Guid Professional = Guid.NewGuid();

    [Fact]
    public void Given_25MinutesAt15000_When_Created_Then_ActIsKept()
    {
        var act = Act.Create(Establishment, Professional, "Consultation", 25, 15000, 0, true, true).Value;

        act.DurationMinutes.ShouldBe(25);
        act.FeeXof.ShouldBe(15000);
        act.EstablishmentId.ShouldBe(Establishment);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(245)]
    [InlineData(241)]
    [InlineData(-5)]
    public void Given_InvalidDuration_When_Created_Then_ActDurationInvalid(int minutes) =>
        Act.Create(Establishment, Professional, "Consultation", minutes, 1000, 0, false, true).Error.Code.ShouldBe("staff.act_duration_invalid");

    [Theory]
    [InlineData(5)]
    [InlineData(240)]
    public void Given_BoundDurations_When_Created_Then_Accepted(int minutes) =>
        Act.Create(Establishment, Professional, "Consultation", minutes, 1000, 0, false, true).IsSuccess.ShouldBeTrue();

    [Theory]
    [InlineData("", 1000, 0)]
    [InlineData("Consultation", -1, 0)]
    [InlineData("Consultation", 1000, -1)]
    public void Given_InvalidLabelOrAmount_When_Created_Then_Refused(string label, int fee, int deposit) =>
        Act.Create(Establishment, Professional, label, 30, fee, deposit, false, true).Error.Code.ShouldBe("staff.act_invalid");

    [Fact]
    public void Given_Act_When_UpdatedWithInvalidDuration_Then_ActIsUnchanged()
    {
        var act = Act.Create(Establishment, Professional, "Consultation", 30, 1000, 0, false, true).Value;

        act.Update(Professional, "Autre", 7, 2000, 0, false, true).Error.Code.ShouldBe("staff.act_duration_invalid");

        act.Label.ShouldBe("Consultation");
        act.DurationMinutes.ShouldBe(30);
    }

    [Fact]
    public void Given_Act_When_Updated_Then_ValuesAreReplaced()
    {
        var act = Act.Create(Establishment, Professional, "Consultation", 30, 1000, 0, false, true).Value;

        act.Update(Professional, "Suivi", 45, 2000, 500, true, false).IsSuccess.ShouldBeTrue();

        (act.Label, act.DurationMinutes, act.FeeXof, act.DepositXof, act.CmuCovered, act.OnlineBooking).ShouldBe(("Suivi", 45, 2000, 500, true, false));
    }
}
