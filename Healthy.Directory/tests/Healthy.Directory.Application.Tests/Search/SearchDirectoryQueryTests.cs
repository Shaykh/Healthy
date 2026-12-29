using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.Commands.RebuildSearch;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Application.Queries.GetEstablishmentPublicProfile;
using Healthy.Directory.Application.Queries.GetProfessionalPublicProfile;
using Healthy.Directory.Application.Queries.SearchDirectory;
using Moq;
using Shouldly;

namespace Healthy.Directory.Application.Tests.Search;

/// <summary>Recherche et fiches publiques : validation (<c>directory.invalid_search</c>), défauts du contrat, normalisation du texte, données réduites, <c>directory.not_found</c>.</summary>
public sealed class SearchDirectoryQueryTests
{
    private readonly Mock<IDirectorySearchReader> _reader = new();
    private DirectorySearchCriteria? _criteria;

    public SearchDirectoryQueryTests()
    {
        _reader.Setup(r => r.SearchAsync(It.IsAny<DirectorySearchCriteria>(), It.IsAny<CancellationToken>()))
            .Callback<DirectorySearchCriteria, CancellationToken>((c, _) => _criteria = c)
            .ReturnsAsync(new DirectorySearchPage([], 0));
    }

    private static SearchDirectoryQuery Query(
        string? q = null, double? lat = null, double? lon = null, double? radiusKm = null, string? sort = null, int? maxFee = null, string? mode = null, string? gender = null, int? page = null, int? pageSize = null) =>
        new(q, null, null, null, lat, lon, radiusKm, null, maxFee, null, mode, gender, sort, page, pageSize);

    private Task<Healthy.Shared.Domain.Common.Result<PagedDirectoryResponse>> Run(SearchDirectoryQuery query) =>
        new SearchDirectoryQueryHandler(_reader.Object).HandleAsync(query, CancellationToken.None);

    [Theory]
    [MemberData(nameof(InvalidQueries))]
    public async Task Given_InvalidSearch_When_Handled_Then_TheErrorIsDirectoryInvalidSearchAndNothingIsRead(SearchDirectoryQuery query)
    {
        var result = await Run(query);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("directory.invalid_search");
        _reader.Verify(r => r.SearchAsync(It.IsAny<DirectorySearchCriteria>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    public static TheoryData<SearchDirectoryQuery> InvalidQueries() => new()
    {
        Query(lat: 5.3),
        Query(lon: -4.0),
        Query(lat: 91, lon: 0),
        Query(lat: 5.3, lon: -181),
        Query(lat: 5.3, lon: -4.0, radiusKm: 0.5),
        Query(lat: 5.3, lon: -4.0, radiusKm: 51),
        Query(sort: "distance"),
        Query(sort: "popularity"),
        Query(maxFee: -1),
        Query(mode: "fax"),
        Query(gender: "other"),
        Query(page: 0),
        Query(pageSize: 0),
        Query(pageSize: 101)
    };

    [Fact]
    public async Task Given_NoPosition_When_Searching_Then_DefaultsAreAvailabilitySortPageOneOfTwentyAndNoRadius()
    {
        await Run(Query());

        _criteria.ShouldNotBeNull();
        _criteria.Sort.ShouldBe("availability");
        _criteria.Skip.ShouldBe(0);
        _criteria.Take.ShouldBe(20);
        _criteria.RadiusMeters.ShouldBeNull();
        _criteria.Text.ShouldBeNull();
    }

    [Fact]
    public async Task Given_PositionWithoutRadius_When_Searching_Then_TheRadiusIsFiveKilometres()
    {
        await Run(Query(lat: 5.33, lon: -4.08));

        _criteria!.RadiusMeters.ShouldBe(5000);
    }

    [Fact]
    public async Task Given_AccentedTextAndThirdPage_When_Searching_Then_TheTextIsNormalizedAndTheSkipFollows()
    {
        await Run(Query(q: "  Pédiatre ", page: 3, pageSize: 10));

        _criteria!.Text.ShouldBe("pediatre");
        _criteria.Skip.ShouldBe(20);
        _criteria.Take.ShouldBe(10);
    }

    [Fact]
    public async Task Given_RowsWithPosition_When_Searching_Then_DistanceIsRoundedAndSponsoredIsAlwaysFalse()
    {
        var row = new DirectorySearchRow("professional", Guid.NewGuid(), Guid.NewGuid(), "Awa Konan", ["pediatrie"], "yopougon", null, null, 1234.6, 15000, false, ["in_person"], true, null, 5.3364, -4.0267);
        _reader.Setup(r => r.SearchAsync(It.IsAny<DirectorySearchCriteria>(), It.IsAny<CancellationToken>())).ReturnsAsync(new DirectorySearchPage([row], 1));

        var withPosition = await Run(Query(lat: 5.33, lon: -4.08));
        var withoutPosition = await Run(Query());

        withPosition.Value.Items[0].DistanceMeters.ShouldBe(1235);
        withPosition.Value.Items[0].Sponsored.ShouldBeFalse();
        withoutPosition.Value.Items[0].DistanceMeters.ShouldBeNull();
        withPosition.Value.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Given_RowWithSitePosition_When_Searching_Then_TheEntryCarriesTheSiteLocation()
    {
        var withSite = new DirectorySearchRow("professional", Guid.NewGuid(), Guid.NewGuid(), "Awa Konan", ["pediatrie"], "yopougon", null, null, null, 15000, false, ["in_person"], true, null, 5.3364, -4.0267);
        var withoutSite = withSite with { TargetId = Guid.NewGuid(), Latitude = null, Longitude = null };
        _reader.Setup(r => r.SearchAsync(It.IsAny<DirectorySearchCriteria>(), It.IsAny<CancellationToken>())).ReturnsAsync(new DirectorySearchPage([withSite, withoutSite], 2));

        var result = await Run(Query());

        result.Value.Items[0].Location.ShouldNotBeNull();
        result.Value.Items[0].Location!.Latitude.ShouldBe(5.3364);
        result.Value.Items[0].Location!.Longitude.ShouldBe(-4.0267);
        result.Value.Items[1].Location.ShouldBeNull();
        result.Value.Items[0].ToFieldMap(null).ShouldContainKey("location");
        result.Value.Items[1].ToFieldMap(null).ShouldNotContainKey("location");
    }

    [Fact]
    public void Given_Entry_When_BuildingTheFieldMap_Then_NullsAreOmittedAndFieldsReduceTheResponse()
    {
        var entry = new DirectoryEntryResponse(Guid.NewGuid(), "professional", Guid.NewGuid(), "Awa Konan", ["pediatrie"], "yopougon", null, null, null, 15000, false, ["in_person"], true, false, null, null);

        var full = entry.ToFieldMap(null);
        var reduced = entry.ToFieldMap(new HashSet<string> { "displayName", "unknown" });

        full.ShouldNotContainKey("distanceMeters");
        full.ShouldNotContainKey("nextAvailableAt");
        full.ShouldContainKey("feeMinXof");
        reduced.Keys.Order().ShouldBe(["displayName", "id", "kind"]);
    }

    [Fact]
    public async Task Given_UnpublishedProfessional_When_GettingTheProfile_Then_TheErrorIsDirectoryNotFound()
    {
        _reader.Setup(r => r.GetProfessionalAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((ProfessionalPublicData?)null);

        var result = await new GetProfessionalPublicProfileQueryHandler(_reader.Object, Microsoft.Extensions.Options.Options.Create(new OnlinePaymentOptions())).HandleAsync(new GetProfessionalPublicProfileQuery(Guid.NewGuid()), CancellationToken.None);

        result.Error.Code.ShouldBe("directory.not_found");
    }

    [Fact]
    public async Task Given_UnpublishedEstablishment_When_GettingTheProfile_Then_TheErrorIsDirectoryNotFound()
    {
        _reader.Setup(r => r.GetEstablishmentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((EstablishmentPublicData?)null);

        var result = await new GetEstablishmentPublicProfileQueryHandler(_reader.Object, Microsoft.Extensions.Options.Options.Create(new OnlinePaymentOptions())).HandleAsync(new GetEstablishmentPublicProfileQuery(Guid.NewGuid()), CancellationToken.None);

        result.Error.Code.ShouldBe("directory.not_found");
    }

    [Fact]
    public async Task Given_RebuildCommand_When_Handled_Then_TheProjectorRebuildsEverythingAndTheCountIsReturned()
    {
        var projector = new Mock<ISearchProjector>();
        projector.Setup(p => p.RebuildAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(4);

        var result = await new RebuildSearchCommandHandler(projector.Object).HandleAsync(new RebuildSearchCommand(), CancellationToken.None);

        result.Value.ShouldBe(4);
    }

    [Fact]
    public async Task Given_RepublishOption_When_Handled_Then_ListingsAreRepublishedAfterTheRebuild()
    {
        var order = new List<string>();
        var projector = new Mock<ISearchProjector>();
        projector.Setup(p => p.RebuildAllAsync(It.IsAny<CancellationToken>())).Callback(() => order.Add("rebuild")).ReturnsAsync(4);
        projector.Setup(p => p.RepublishListingsAsync(It.IsAny<CancellationToken>())).Callback(() => order.Add("republish")).ReturnsAsync(9);

        var result = await new RebuildSearchCommandHandler(projector.Object).HandleAsync(new RebuildSearchCommand(Republish: true), CancellationToken.None);

        result.Value.ShouldBe(4);
        order.ShouldBe(["rebuild", "republish"]);
    }

    [Fact]
    public async Task Given_NoRepublishOption_When_Handled_Then_ListingsAreNotRepublished()
    {
        var projector = new Mock<ISearchProjector>();
        projector.Setup(p => p.RebuildAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(4);

        await new RebuildSearchCommandHandler(projector.Object).HandleAsync(new RebuildSearchCommand(), CancellationToken.None);

        projector.Verify(p => p.RepublishListingsAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
