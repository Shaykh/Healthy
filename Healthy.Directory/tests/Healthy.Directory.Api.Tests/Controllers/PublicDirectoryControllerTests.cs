using Healthy.Directory.Api.Controllers;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Queries.GetEstablishmentPublicProfile;
using Healthy.Directory.Application.Queries.GetProfessionalPublicProfile;
using Healthy.Directory.Application.Queries.SearchDirectory;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;

namespace Healthy.Directory.Api.Tests.Controllers;

/// <summary>Contrôleur de l'annuaire public : transmission des critères, mode « données réduites » (<c>fields</c>, RG-027) et traduction des échecs. Handlers simulés.</summary>
public sealed class PublicDirectoryControllerTests
{
    private static readonly Guid Id = Guid.NewGuid();
    private static readonly Error NotPublished = Error.NotFound("directory.not_found", "Directory entry", Id);

    private readonly PublicDirectoryController _controller = new();

    private static DirectoryEntryResponse Entry() =>
        new(Id, "professional", Guid.NewGuid(), "Awa Konaté", ["pediatrie"], "yopougon", null, "Près du marché", 1200, 5000, true, ["in_person"], true, false, null, new GeoPointResponse(5.34, -4.07));

    private static Mock<IQueryHandler<SearchDirectoryQuery, Result<PagedDirectoryResponse>>> SearchMock(Result<PagedDirectoryResponse> result)
    {
        var handler = new Mock<IQueryHandler<SearchDirectoryQuery, Result<PagedDirectoryResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<SearchDirectoryQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return handler;
    }

    private Task<IActionResult> Search(IQueryHandler<SearchDirectoryQuery, Result<PagedDirectoryResponse>> handler, string? fields) =>
        _controller.Search(handler, "pediatre", null, null, null, null, null, null, null, null, null, null, null, null, null, null, fields, CancellationToken.None);

    [Fact]
    public async Task Given_NoFields_When_Searching_Then_EveryNonNullFieldIsReturnedWithThePage()
    {
        var page = new PagedDirectoryResponse([Entry()], 1, 20, 1);

        var result = await Search(SearchMock(Result.Success(page)).Object, null);

        var ok = result.ShouldBeOfType<OkObjectResult>();
        ok.Value.ShouldNotBeNull();
        var items = (IEnumerable<IReadOnlyDictionary<string, object?>>)ok.Value.GetType().GetProperty("items")!.GetValue(ok.Value)!;
        items.Single().ShouldContainKey("displayName");
        items.Single().ShouldContainKey("distanceMeters");
    }

    [Fact]
    public async Task Given_ReducedFields_When_Searching_Then_OnlyIdKindAndTheRequestedFieldsAreReturned()
    {
        var page = new PagedDirectoryResponse([Entry()], 1, 20, 1);

        var result = await Search(SearchMock(Result.Success(page)).Object, " displayName , commune ");

        var ok = result.ShouldBeOfType<OkObjectResult>();
        var items = (IEnumerable<IReadOnlyDictionary<string, object?>>)ok.Value!.GetType().GetProperty("items")!.GetValue(ok.Value)!;
        items.Single().Keys.OrderBy(k => k, StringComparer.Ordinal).ShouldBe(["commune", "displayName", "id", "kind"]);
    }

    [Fact]
    public async Task Given_InvalidSearch_When_Searching_Then_TheValidationStatusIsReturned()
    {
        var result = await Search(SearchMock(Result.Failure<PagedDirectoryResponse>(Error.Validation("directory.invalid_search", "Invalid"))).Object, null);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
    }



    [Fact]
    public async Task Given_FullSearchQuery_When_Searching_Then_EveryParameterIsTransmittedToTheQueryInOrder()
    {
        var handler = SearchMock(Result.Success(new PagedDirectoryResponse([Entry()], 1, 20, 1)));
        var before = new DateTime(2026, 12, 30, 0, 0, 0, DateTimeKind.Utc);

        await _controller.Search(handler.Object, "pediatre", "pediatrie", "yopougon", "selmer", 5.34, -4.07, 3.5, before, 12000, true, "in_person", "female", "distance", 2, 10, null, CancellationToken.None);

        handler.Verify(h => h.HandleAsync(
            It.Is<SearchDirectoryQuery>(q => q.Q == "pediatre" && q.Specialty == "pediatrie" && q.Commune == "yopougon" && q.Neighbourhood == "selmer" && q.Lat == 5.34 && q.Lon == -4.07
                && q.RadiusKm == 3.5 && q.AvailableBefore == before && q.MaxFeeXof == 12000 && q.AcceptsCmu == true && q.Mode == "in_person" && q.Gender == "female" && q.Sort == "distance"
                && q.Page == 2 && q.PageSize == 10),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_APage_When_Searching_Then_TheEnvelopeCarriesThePagingOfTheHandler()
    {
        var result = await Search(SearchMock(Result.Success(new PagedDirectoryResponse([Entry()], 3, 10, 27))).Object, null);

        var value = result.ShouldBeOfType<OkObjectResult>().Value!;
        value.GetType().GetProperty("page")!.GetValue(value).ShouldBe(3);
        value.GetType().GetProperty("pageSize")!.GetValue(value).ShouldBe(10);
        value.GetType().GetProperty("totalCount")!.GetValue(value).ShouldBe(27);
    }

    [Fact]
    public async Task Given_PublishedProfessional_When_Getting_Then_TheQueryCarriesTheIdAndTheProfileIsReturned()
    {
        var profile = new ProfessionalPublicProfileResponse(Id, "Awa Konaté", "doctor", ["pediatrie"], "female", "Bio", true, [], [], 15000, ["on_site"]);
        var handler = new Mock<IQueryHandler<GetProfessionalPublicProfileQuery, Result<ProfessionalPublicProfileResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetProfessionalPublicProfileQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(profile));

        var result = await _controller.GetProfessional(handler.Object, Id, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeSameAs(profile);
        handler.Verify(h => h.HandleAsync(It.Is<GetProfessionalPublicProfileQuery>(q => q.ProfessionalId == Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_PublishedEstablishment_When_Getting_Then_TheQueryCarriesTheIdAndTheProfileIsReturned()
    {
        var profile = new EstablishmentPublicProfileResponse(Id, "Clinique Sainte-Marie", "clinic", true, [], ["Consultation"], true, ["on_site"], []);
        var handler = new Mock<IQueryHandler<GetEstablishmentPublicProfileQuery, Result<EstablishmentPublicProfileResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetEstablishmentPublicProfileQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(profile));

        var result = await _controller.GetEstablishment(handler.Object, Id, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeSameAs(profile);
        handler.Verify(h => h.HandleAsync(It.Is<GetEstablishmentPublicProfileQuery>(q => q.EstablishmentId == Id), It.IsAny<CancellationToken>()), Times.Once);
    }
    [Fact]
    public async Task Given_UnpublishedProfessional_When_Getting_Then_NotFound()
    {
        var handler = new Mock<IQueryHandler<GetProfessionalPublicProfileQuery, Result<ProfessionalPublicProfileResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetProfessionalPublicProfileQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ProfessionalPublicProfileResponse>(NotPublished));

        var result = await _controller.GetProfessional(handler.Object, Id, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
    }


    [Fact]
    public async Task Given_UnpublishedEstablishment_When_Getting_Then_NotFound()
    {
        var handler = new Mock<IQueryHandler<GetEstablishmentPublicProfileQuery, Result<EstablishmentPublicProfileResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetEstablishmentPublicProfileQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<EstablishmentPublicProfileResponse>(NotPublished));

        var result = await _controller.GetEstablishment(handler.Object, Id, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
    }
}
