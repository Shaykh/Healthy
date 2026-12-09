using Healthy.Directory.Domain;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Directory.Domain.Tests;

/// <summary>Entrées de référentiel (D15).</summary>
public sealed class ReferentialEntryTests
{
    [Fact]
    public void Given_Profession_When_Created_Then_RequiresOrderRegistrationIsKept()
    {
        var entry = ReferentialEntry.Create(ReferentialKinds.Professions, "medecin", "Médecin", null, true, true).Value;

        entry.RequiresOrderRegistration.ShouldBe(true);
    }

    [Fact]
    public void Given_ProfessionWithoutFlag_When_Created_Then_OrderRegistrationDefaultsToFalse()
    {
        ReferentialEntry.Create(ReferentialKinds.Professions, "infirmier", "Infirmier", null, true, null).Value.RequiresOrderRegistration.ShouldBe(false);
    }

    [Fact]
    public void Given_Commune_When_Created_Then_RequiresOrderRegistrationIsNotApplicable()
    {
        ReferentialEntry.Create(ReferentialKinds.Communes, "cocody", "Cocody", null, true, true).Value.RequiresOrderRegistration.ShouldBeNull();
    }

    [Fact]
    public void Given_UnknownKind_When_Created_Then_ItIsNotFound()
    {
        var result = ReferentialEntry.Create("colours", "red", "Rouge", null, true, null);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public void Given_ActiveEntry_When_Deactivated_Then_ItIsInactive()
    {
        var entry = ReferentialEntry.Create(ReferentialKinds.Specialties, "pediatrie", "Pédiatrie", null, true, null).Value;

        entry.Update("Pédiatrie", null, active: false, null).IsSuccess.ShouldBeTrue();

        entry.Active.ShouldBeFalse();
    }

    [Fact]
    public void Given_EmptyLabel_When_Created_Then_TheItemIsRejected()
    {
        ReferentialEntry.Create(ReferentialKinds.Specialties, "x", " ", null, true, null).Error.Code.ShouldBe("directory.invalid_referential_item");
    }
}
