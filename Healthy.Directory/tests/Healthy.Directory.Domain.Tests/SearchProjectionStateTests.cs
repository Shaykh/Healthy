using Healthy.Directory.Domain;
using Shouldly;

namespace Healthy.Directory.Domain.Tests;

/// <summary>Projections publiques de la recherche : un événement plus ancien que l'état courant est ignoré, le rejeu est sans effet (D4, CT-14-016).</summary>
public sealed class SearchProjectionStateTests
{
    private static readonly DateTime T0 = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Given_Profile_When_OlderEventApplied_Then_ItIsIgnored()
    {
        var profile = PractitionerProfile.Create(Guid.NewGuid(), "Awa Konan", "female", "doctor", ["pediatrie"], null, T0);

        profile.Apply("Ancien nom", null, null, [], null, T0.AddMinutes(-1)).ShouldBeFalse();

        profile.DisplayName.ShouldBe("Awa Konan");
    }

    [Fact]
    public void Given_Profile_When_NewerEventApplied_Then_TheWholeStateIsReplaced()
    {
        var profile = PractitionerProfile.Create(Guid.NewGuid(), "Awa Konan", "female", "doctor", ["pediatrie"], "Bio", T0);

        profile.Apply("Awa Konan-Yao", null, "doctor", ["pediatrie", "cardiologie"], null, T0.AddMinutes(1)).ShouldBeTrue();

        profile.DisplayName.ShouldBe("Awa Konan-Yao");
        profile.Gender.ShouldBeNull();
        profile.SpecialtyCodes.ShouldBe(["pediatrie", "cardiologie"]);
        profile.Bio.ShouldBeNull();
    }

    [Fact]
    public void Given_Profile_When_SameEventReplayed_Then_TheStateIsUnchanged()
    {
        var profile = PractitionerProfile.Create(Guid.NewGuid(), "Awa Konan", "female", "doctor", ["pediatrie"], "Bio", T0);

        profile.Apply("Awa Konan", "female", "doctor", ["pediatrie"], "Bio", T0).ShouldBeTrue();

        profile.DisplayName.ShouldBe("Awa Konan");
        profile.SpecialtyCodes.ShouldBe(["pediatrie"]);
    }

    [Fact]
    public void Given_DeletedAct_When_OlderUpdateArrivesLate_Then_TheTombstoneStays()
    {
        var act = PublicAct.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Consultation", 30, 15000, 0, false, true, deleted: true, T0);

        act.Apply(act.ProfessionalId, "Consultation", 30, 15000, 0, false, true, deleted: false, T0.AddMinutes(-5)).ShouldBeFalse();

        act.Deleted.ShouldBeTrue();
    }

    [Fact]
    public void Given_Availability_When_NullAndNewer_Then_ItIsClearedButAnOlderOneIsIgnored()
    {
        var availability = PractitionerAvailability.Create(Guid.NewGuid(), Guid.NewGuid(), T0.AddDays(2), T0);

        availability.Apply(null, T0.AddMinutes(1)).ShouldBeTrue();
        availability.NextAvailableAt.ShouldBeNull();
        availability.Apply(T0.AddDays(1), T0).ShouldBeFalse();
        availability.NextAvailableAt.ShouldBeNull();
    }

    [Fact]
    public void Given_CoverageState_When_OlderCatalogueArrives_Then_ItIsIgnored()
    {
        var kept = Guid.NewGuid();
        var state = CoverageCatalogState.Create(Guid.NewGuid(), T0, [kept, kept]);

        state.ConventionedEstablishmentIds.ShouldBe([kept]);
        state.Apply(Guid.NewGuid(), T0.AddDays(-1), []).ShouldBeFalse();
        state.ConventionedEstablishmentIds.ShouldBe([kept]);
    }
}
