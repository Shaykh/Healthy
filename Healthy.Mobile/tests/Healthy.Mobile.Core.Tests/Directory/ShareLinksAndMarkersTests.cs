using Healthy.Mobile.Core.Directory;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

public class ShareLinksAndMarkersTests
{
    private static readonly Guid Id = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Theory]
    [InlineData("https://patient.recette.seneya.local")]
    [InlineData("https://patient.recette.seneya.local/")]
    public void Given_ABaseUrlWithOrWithoutSlash_When_BuildingTheLinks_Then_ThePublicRoutesAreUsed(string baseUrl)
    {
        ShareLinks.Professional(baseUrl, Id).ShouldBe("https://patient.recette.seneya.local/directory/professionals/11111111-1111-1111-1111-111111111111");
        ShareLinks.Establishment(baseUrl, Id).ShouldBe("https://patient.recette.seneya.local/directory/establishments/11111111-1111-1111-1111-111111111111");
    }

    [Fact]
    public void Given_AKind_When_BuildingTheLinkOfATarget_Then_ItFollowsTheKind()
    {
        ShareLinks.For("https://x.test", DirectoryKinds.Establishment, Id).ShouldContain("/directory/establishments/");
        ShareLinks.For("https://x.test", DirectoryKinds.Professional, Id).ShouldContain("/directory/professionals/");
    }

    [Fact]
    public void Given_EntriesAndAUser_When_BuildingMarkers_Then_OnlyLocatedEntriesAndTheUserRemain()
    {
        var located = FakeDirectoryApi.Entry("Dr A", new GeoPosition(5.3, -4.0));
        var unlocated = FakeDirectoryApi.Entry("Dr B");

        var markers = MapMarkers.From([located, unlocated], new GeoPosition(5.35, -4.02));

        markers.Count.ShouldBe(2);
        markers.First(m => !m.IsUser).Id.ShouldBe(located.Id);
        markers.First(m => !m.IsUser).Kind.ShouldBe(DirectoryKinds.Professional);
        markers.Single(m => m.IsUser).Position.ShouldBe(new GeoPosition(5.35, -4.02));
        MapMarkers.From([unlocated], null).ShouldBeEmpty();
    }
}
