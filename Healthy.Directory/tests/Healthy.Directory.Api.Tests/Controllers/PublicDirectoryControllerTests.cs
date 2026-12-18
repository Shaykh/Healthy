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

    private static IQueryHandler<SearchDirectoryQuery, Result<PagedDirectoryResponse>> SearchHandler(Result<PagedDirectoryResponse> result)
    {
        var handler = new Mock<IQueryHandler<SearchDirectoryQuery, Result<PagedDirectoryResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<SearchDirectoryQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return handler.Object;
    }

    private Task<IActionResult> Search(IQueryHandler<SearchDirectoryQuery, Result<PagedDirectoryResponse>> handler, string? fields) =>
        _controller.Search(handler, "pediatre", null, null, null, null, null, null, null, null, null, null, null, null, null, null, fields, CancellationToken.None);

    [Fact]
    public async Task Given_NoFields_When_Searching_Then_EveryNonNullFieldIsReturnedWithThePage()
    {
        var page = new PagedDirectoryResponse([Entry()], 1, 20, 1);

        var result = await Search(SearchHandler(Result.Success(page)), null);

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

        var result = await Search(SearchHandler(Result.Success(page)), " displayName , commune ");

        var ok = result.ShouldBeOfType<OkObjectResult>();
        var items = (IEnumerable<IReadOnlyDictionary<string, object?>>)ok.Value!.GetType().GetProperty("items")!.GetValue(ok.Value)!;
        items.Single().Keys.OrderBy(k => k, StringComparer.Ordinal).ShouldBe(["commune", "displayName", "id", "kind"]);
    }

    [Fact]
    public async Task Given_InvalidSearch_When_Searching_Then_TheValidationStatusIsReturned()
    {
        var result = await Search(SearchHandler(Result.Failure<PagedDirectoryResponse>(Error.Validation("directory.invalid_search", "Invalid"))), null);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
    }

    [Fact]
    public async Task Given_PublishedProfessional_When_Getting_Then_Ok()
    {
        var handler = new Mock<IQueryHandler<GetProfessionalPublicProfileQuery, Result<ProfessionalPublicProfileResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetProfessionalPublicProfileQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<ProfessionalPublicProfileResponse>(null!));

        var result = await _controller.GetProfessional(handler.Object, Id, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        handler.Verify(h => h.HandleAsync(It.Is<GetProfessionalPublicProfileQuery>(q => q.ProfessionalId == Id), It.IsAny<CancellationToken>()), Times.Once);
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
    public async Task Given_PublishedEstablishment_When_Getting_Then_Ok()
    {
        var handler = new Mock<IQueryHandler<GetEstablishmentPublicProfileQuery, Result<EstablishmentPublicProfileResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetEstablishmentPublicProfileQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<EstablishmentPublicProfileResponse>(null!));

        var result = await _controller.GetEstablishment(handler.Object, Id, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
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
