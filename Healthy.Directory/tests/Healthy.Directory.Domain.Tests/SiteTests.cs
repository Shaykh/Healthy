using Healthy.Directory.Domain;
using Shouldly;

namespace Healthy.Directory.Domain.Tests;

/// <summary>Site d'un établissement : position facultative et complétude (RG-012, US-008 critère 2).</summary>
public sealed class SiteTests
{
    private static readonly Guid EstablishmentId = Guid.NewGuid();
    private const string Hours = "{\"monday\":[\"08:00-17:00\"]}";

    [Fact]
    public void Given_CommuneLandmarkAndHoursWithoutPosition_When_Creating_Then_TheSiteIsComplete()
    {
        var site = Site.Create(EstablishmentId, "Site principal", "cocody", null, null, "Face a la pharmacie", null, null, Hours).Value;

        site.IsComplete.ShouldBeTrue();
        site.Latitude.ShouldBeNull();
    }

    [Fact]
    public void Given_NoAddressNorLandmark_When_Creating_Then_TheSiteIsIncomplete()
    {
        Site.Create(EstablishmentId, "Site", "cocody", null, null, null, null, null, Hours).Value.IsComplete.ShouldBeFalse();
    }

    [Fact]
    public void Given_NoOpeningHours_When_Creating_Then_TheSiteIsIncomplete()
    {
        Site.Create(EstablishmentId, "Site", "cocody", null, "Rue 12", null, null, null, null).Value.IsComplete.ShouldBeFalse();
    }

    [Fact]
    public void Given_LatitudeWithoutLongitude_When_Creating_Then_TheSiteIsRejected()
    {
        Site.Create(EstablishmentId, "Site", "cocody", null, "Rue 12", null, 5.3, null, Hours).Error.Code.ShouldBe("directory.invalid_site");
    }

    [Fact]
    public void Given_PositionOutOfRange_When_Creating_Then_TheSiteIsRejected()
    {
        Site.Create(EstablishmentId, "Site", "cocody", null, "Rue 12", null, 91, 0, Hours).Error.Code.ShouldBe("directory.invalid_site");
    }

    [Fact]
    public void Given_NoName_When_Creating_Then_TheSiteIsRejected()
    {
        Site.Create(EstablishmentId, " ", "cocody", null, "Rue 12", null, null, null, Hours).Error.Code.ShouldBe("directory.invalid_site");
    }
}
