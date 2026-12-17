using System.Reflection;
using Healthy.Compliance.Api.Controllers;
using Healthy.Compliance.Application.Commands.ImportCoverageCatalog;
using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Application.Queries.GetCoverageCatalog;
using Healthy.Compliance.Application.Queries.ListCoverageCatalogVersions;
using Healthy.Compliance.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Compliance.Api.Tests.Controllers;

public sealed class CoverageControllersTests
{
    private static CoverageCatalogResponse Catalog() => new() { Source = "s", ReferenceDate = new DateOnly(2026, 12, 1), UpdatedAt = DateTime.UtcNow };

    [Fact]
    public async Task Given_NoCatalog_When_Reading_Then_NotFound()
    {
        var handler = new Mock<IQueryHandler<GetCoverageCatalogQuery, Result<CoverageCatalogResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetCoverageCatalogQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<CoverageCatalogResponse>(ComplianceErrors.CoverageCatalogMissing));

        var result = await new CoverageController().Get(handler.Object, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_Catalog_When_Reading_Then_Ok()
    {
        var handler = new Mock<IQueryHandler<GetCoverageCatalogQuery, Result<CoverageCatalogResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetCoverageCatalogQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(Catalog()));

        var result = await new CoverageController().Get(handler.Object, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task Given_InvalidCatalog_When_Importing_Then_BadRequest()
    {
        var handler = new Mock<ICommandHandler<ImportCoverageCatalogCommand, Result<CoverageCatalogResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<ImportCoverageCatalogCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<CoverageCatalogResponse>(ComplianceErrors.InvalidCoverageCatalog("no service")));

        var result = await new AdminCoverageController().Import(handler.Object, new CoverageCatalogImportRequest(), CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
    }

    [Fact]
    public async Task Given_ValidCatalog_When_Importing_Then_Ok()
    {
        var handler = new Mock<ICommandHandler<ImportCoverageCatalogCommand, Result<CoverageCatalogResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<ImportCoverageCatalogCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(Catalog()));

        var result = await new AdminCoverageController().Import(handler.Object, new CoverageCatalogImportRequest { Source = "s" }, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
    }

    [Fact]
    public void Given_CatalogRead_When_Inspected_Then_RouteIsAnonymous()
    {
        var action = typeof(CoverageController).GetMethod(nameof(CoverageController.Get))!;

        action.GetCustomAttribute<AllowAnonymousAttribute>().ShouldNotBeNull();
        action.GetCustomAttribute<AuthorizeAttribute>().ShouldBeNull();
    }

    [Theory]
    [InlineData(nameof(AdminCoverageController.Import))]
    [InlineData(nameof(AdminCoverageController.ListVersions))]
    public void Given_AdminRoutes_When_Inspected_Then_ReservedToPlatformAdmin(string actionName)
    {
        var action = typeof(AdminCoverageController).GetMethod(actionName)!;

        action.GetCustomAttribute<AuthorizeAttribute>()!.Policy.ShouldBe(Policies.AdministerPlatform);
    }

    [Fact]
    public void Given_Import_When_Inspected_Then_IdempotentAttributeIsPresent() =>
        typeof(AdminCoverageController).GetMethod(nameof(AdminCoverageController.Import))!.GetCustomAttribute<IdempotentAttribute>().ShouldNotBeNull();
}
