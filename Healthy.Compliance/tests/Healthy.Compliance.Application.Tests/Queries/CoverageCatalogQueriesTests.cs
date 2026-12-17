using Healthy.Compliance.Application.Queries.GetCoverageCatalog;
using Healthy.Compliance.Application.Queries.ListCoverageCatalogVersions;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;

namespace Healthy.Compliance.Application.Tests.Queries;

public sealed class CoverageCatalogQueriesTests
{
    private static readonly DateTime Now = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);
    private readonly Mock<ICoverageCatalogRepository> _repository = new();

    private static CoverageCatalogVersion Version(DateTime at, params Guid[] establishments) =>
        CoverageCatalogVersion.Import("source", new DateOnly(2026, 11, 1), [new CoveredService("A", "Un", 0.25m)], establishments, "kc-admin", at).Value;

    [Fact]
    public async Task Given_NoCatalogImported_When_Reading_Then_NotFoundWithStableCode()
    {
        _repository.Setup(r => r.GetCurrentAsync(It.IsAny<CancellationToken>())).ReturnsAsync((CoverageCatalogVersion?)null);

        var result = await new GetCoverageCatalogQueryHandler(_repository.Object).HandleAsync(new GetCoverageCatalogQuery(), CancellationToken.None);

        result.Error.Code.ShouldBe("compliance.coverage_catalog_missing");
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task Given_CurrentVersion_When_Reading_Then_ReturnsItWithImportDateAsUpdatedAt()
    {
        var establishment = Guid.NewGuid();
        _repository.Setup(r => r.GetCurrentAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Version(Now, establishment));

        var result = await new GetCoverageCatalogQueryHandler(_repository.Object).HandleAsync(new GetCoverageCatalogQuery(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.UpdatedAt.ShouldBe(Now);
        result.Value.ReferenceDate.ShouldBe(new DateOnly(2026, 11, 1));
        result.Value.ConventionedEstablishmentIds.ShouldBe([establishment]);
        result.Value.CoveredServices.Single().PatientShareRate.ShouldBe(0.25m);
    }

    [Fact]
    public async Task Given_TwoVersions_When_Listing_Then_NewestIsMarkedCurrentAndCountsAreGiven()
    {
        var newest = Version(Now, Guid.NewGuid(), Guid.NewGuid());
        var oldest = Version(Now.AddDays(-30));
        _repository.Setup(r => r.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([newest, oldest]);

        var result = await new ListCoverageCatalogVersionsQueryHandler(_repository.Object).HandleAsync(new ListCoverageCatalogVersionsQuery(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count.ShouldBe(2);
        result.Value[0].Current.ShouldBeTrue();
        result.Value[0].ConventionedEstablishmentCount.ShouldBe(2);
        result.Value[0].ServiceCount.ShouldBe(1);
        result.Value[0].ImportedBy.ShouldBe("kc-admin");
        result.Value[1].Current.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoVersion_When_Listing_Then_EmptyList()
    {
        _repository.Setup(r => r.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var result = await new ListCoverageCatalogVersionsQueryHandler(_repository.Object).HandleAsync(new ListCoverageCatalogVersionsQuery(), CancellationToken.None);

        result.Value.ShouldBeEmpty();
    }
}
