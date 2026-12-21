using Healthy.Mobile.Core.Directory;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

/// <summary>Bascule Liste / Carte de la recherche (ANO-14-13, REV-14-012) : seul le bouton de la vue affichée est marqué comme actif.</summary>
public sealed class SearchViewButtonsTests
{
    [Fact]
    public void Given_TheListView_When_StylingTheViewButtons_Then_OnlyTheListButtonIsActive()
    {
        SearchViewButtons.IsActive(SearchViewKind.List, showMap: false).ShouldBeTrue();
        SearchViewButtons.IsActive(SearchViewKind.Map, showMap: false).ShouldBeFalse();
    }

    [Fact]
    public void Given_TheMapView_When_StylingTheViewButtons_Then_OnlyTheMapButtonIsActive()
    {
        SearchViewButtons.IsActive(SearchViewKind.Map, showMap: true).ShouldBeTrue();
        SearchViewButtons.IsActive(SearchViewKind.List, showMap: true).ShouldBeFalse();
    }
}
