using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

public class CoverageViewModelTests
{
    private readonly FakeDirectoryApi _api = new();

    [Fact]
    public async Task Given_ACatalog_When_Loading_Then_ServicesShareAndDateAreShown()
    {
        var vm = new CoverageViewModel(_api);

        await vm.LoadAsync();

        vm.IsMissing.ShouldBeFalse();
        vm.Services.Select(s => s.PatientShareText).ShouldBe(["30 %", string.Empty]);
        vm.Services[0].Label.ShouldBe("Consultation generale");
        vm.ConventionedCount.ShouldBe(2);
        vm.UpdatedAt.ShouldBe(new DateTimeOffset(2026, 12, 2, 8, 0, 0, TimeSpan.Zero));
        vm.ReferenceDate.ShouldBe(new DateOnly(2026, 12, 1));
    }

    [Fact]
    public async Task Given_NoCatalogImported_When_Loading_Then_AMissingMessageIsShownNotAnError()
    {
        _api.Catalog = ApiResult<CoverageCatalogModel>.Failure(FakeDirectoryApi.Problem("compliance.coverage_catalog_missing", 404));
        var vm = new CoverageViewModel(_api);

        await vm.LoadAsync();

        vm.IsMissing.ShouldBeTrue();
        vm.HasError.ShouldBeFalse();
        vm.Services.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AnotherError_When_Loading_Then_TheErrorIsShown()
    {
        _api.Catalog = ApiResult<CoverageCatalogModel>.Failure(FakeDirectoryApi.Problem("common.internal", 500));
        var vm = new CoverageViewModel(_api);

        await vm.LoadAsync();

        vm.IsMissing.ShouldBeFalse();
        vm.ErrorKey.ShouldBe("errors.common.internal");
    }
}
