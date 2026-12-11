using Healthy.Directory.Domain;
using Shouldly;

namespace Healthy.Directory.Domain.Tests;

/// <summary>Projections de Staff : appartenances et état des professionnels, avec garde contre les événements reçus dans le désordre (D10).</summary>
public sealed class ProjectionTests
{
    private static readonly DateTime T0 = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Given_ActivePractitionerMembership_When_Created_Then_ItIsAnActivePractitioner()
    {
        var membership = EstablishmentPractitioner.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ["practitioner"], "active", T0);

        membership.IsActivePractitioner.ShouldBeTrue();
    }

    [Theory]
    [InlineData("invited")]
    [InlineData("revoked")]
    [InlineData("expired")]
    public void Given_NonActiveMembership_When_Created_Then_ItIsNotAnActivePractitioner(string status)
    {
        EstablishmentPractitioner.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ["practitioner"], status, T0).IsActivePractitioner.ShouldBeFalse();
    }

    [Fact]
    public void Given_MembershipWithoutPractitionerRole_When_Created_Then_ItIsNotAnActivePractitioner()
    {
        EstablishmentPractitioner.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ["receptionist"], "active", T0).IsActivePractitioner.ShouldBeFalse();
    }

    [Fact]
    public void Given_InvitationWithoutProfessional_When_Created_Then_ItIsNotAnActivePractitioner()
    {
        EstablishmentPractitioner.Create(Guid.NewGuid(), Guid.NewGuid(), null, ["practitioner"], "active", T0).IsActivePractitioner.ShouldBeFalse();
    }

    [Fact]
    public void Given_NewerEvent_When_Applied_Then_TheStateChanges()
    {
        var membership = EstablishmentPractitioner.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ["practitioner"], "active", T0);

        membership.Apply(membership.ProfessionalId, ["practitioner"], "revoked", T0.AddMinutes(1)).ShouldBeTrue();

        membership.Status.ShouldBe("revoked");
    }

    [Fact]
    public void Given_OlderEvent_When_Applied_Then_ItIsIgnored()
    {
        var membership = EstablishmentPractitioner.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ["practitioner"], "revoked", T0);

        membership.Apply(membership.ProfessionalId, ["practitioner"], "active", T0.AddMinutes(-1)).ShouldBeFalse();

        membership.Status.ShouldBe("revoked");
    }

    [Fact]
    public void Given_VerifiedProfessional_When_SuspensionIsNewer_Then_TheStateChanges()
    {
        var state = ProfessionalState.Create(Guid.NewGuid(), ProfessionalState.VerifiedStatus, T0);

        state.Apply(ProfessionalState.SuspendedStatus, T0.AddHours(1)).ShouldBeTrue();

        state.IsVerified.ShouldBeFalse();
    }

    [Fact]
    public void Given_SuspendedProfessional_When_StaleVerificationArrives_Then_ItIsIgnored()
    {
        var state = ProfessionalState.Create(Guid.NewGuid(), ProfessionalState.SuspendedStatus, T0);

        state.Apply(ProfessionalState.VerifiedStatus, T0.AddHours(-1)).ShouldBeFalse();

        state.IsVerified.ShouldBeFalse();
    }
}
