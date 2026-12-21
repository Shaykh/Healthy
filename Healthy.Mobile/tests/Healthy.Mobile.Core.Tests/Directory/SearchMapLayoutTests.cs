using Healthy.Mobile.Core.Directory;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

/// <summary>Hauteur du panneau de recherche en vue carte (ANO-14-13) : sa hauteur naturelle, sans défilement, tant que la carte garde sa hauteur minimale.</summary>
public sealed class SearchMapLayoutTests
{
    [Fact]
    public void Given_APanelThatLeavesRoomForTheMap_When_ShowingTheMap_Then_ThePanelKeepsItsNaturalHeight()
    {
        SearchMapLayout.PanelHeight(panelHeight: 520, availableHeight: 800).ShouldBe(520);
    }

    [Fact]
    public void Given_APanelTallerThanTheRoomLeftByTheMap_When_ShowingTheMap_Then_TheMapKeepsItsMinimumHeight()
    {
        SearchMapLayout.MinMapHeight.ShouldBe(240);
        SearchMapLayout.PanelHeight(panelHeight: 900, availableHeight: 800).ShouldBe(800 - SearchMapLayout.MinMapHeight);
    }

    [Fact]
    public void Given_AScreenTooShortForTheMinimumMap_When_ShowingTheMap_Then_ThePanelAndTheMapShareTheHeight()
    {
        SearchMapLayout.PanelHeight(panelHeight: 400, availableHeight: 400).ShouldBe(200);
    }

    [Theory]
    [InlineData(0, 800)]
    [InlineData(-1, 800)]
    [InlineData(380, 0)]
    public void Given_SizesNotMeasuredYet_When_ShowingTheMap_Then_NoHeightIsImposed(double panel, double available)
    {
        SearchMapLayout.PanelHeight(panel, available).ShouldBeNull();
    }
}
