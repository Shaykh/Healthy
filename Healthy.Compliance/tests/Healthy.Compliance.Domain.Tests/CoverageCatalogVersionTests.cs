using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Compliance.Domain.Tests;

public sealed class CoverageCatalogVersionTests
{
    private static readonly DateTime Now = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Reference = new(2026, 12, 1);

    private static CoveredService[] Services() =>
        [new("CONSULT-GEN", "Consultation de médecine générale", 0.1m), new("LAB-BASIC", "Analyses de base", 0m)];

    [Fact]
    public void Given_ValidInput_When_Importing_Then_VersionCarriesDataAndRaisesEvent()
    {
        var establishment = Guid.NewGuid();

        var result = CoverageCatalogVersion.Import("recette, fictif", Reference, Services(), [establishment], "kc-admin", Now);

        result.IsSuccess.ShouldBeTrue();
        var version = result.Value;
        version.Source.ShouldBe("recette, fictif");
        version.ReferenceDate.ShouldBe(Reference);
        version.ImportedAt.ShouldBe(Now);
        version.ImportedBy.ShouldBe("kc-admin");
        version.CoveredServices.Count.ShouldBe(2);
        version.ConventionedEstablishmentIds.ShouldBe([establishment]);
        var raised = version.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<CoverageCatalogImportedEvent>();
        raised.VersionId.ShouldBe(version.Id);
        raised.ConventionedEstablishmentIds.ShouldBe([establishment]);
        raised.ReferenceDate.ShouldBe(Reference);
    }

    [Fact]
    public void Given_NoEstablishment_When_Importing_Then_VersionIsValid() =>
        CoverageCatalogVersion.Import("source", Reference, Services(), [], "kc-admin", Now).IsSuccess.ShouldBeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptySource_When_Importing_Then_InvalidCatalog(string source) =>
        AssertInvalid(CoverageCatalogVersion.Import(source, Reference, Services(), [], "kc-admin", Now));

    [Fact]
    public void Given_SourceOver200Characters_When_Importing_Then_InvalidCatalog() =>
        AssertInvalid(CoverageCatalogVersion.Import(new string('x', 201), Reference, Services(), [], "kc-admin", Now));

    [Fact]
    public void Given_DefaultReferenceDate_When_Importing_Then_InvalidCatalog() =>
        AssertInvalid(CoverageCatalogVersion.Import("source", default, Services(), [], "kc-admin", Now));

    [Fact]
    public void Given_FutureReferenceDate_When_Importing_Then_InvalidCatalog() =>
        AssertInvalid(CoverageCatalogVersion.Import("source", new DateOnly(2026, 12, 18), Services(), [], "kc-admin", Now));

    [Fact]
    public void Given_NoService_When_Importing_Then_InvalidCatalog() =>
        AssertInvalid(CoverageCatalogVersion.Import("source", Reference, [], [], "kc-admin", Now));

    [Fact]
    public void Given_DuplicateServiceCode_When_Importing_Then_InvalidCatalog() =>
        AssertInvalid(CoverageCatalogVersion.Import("source", Reference, [new("A", "Un", 0.1m), new("A", "Deux", 0.2m)], [], "kc-admin", Now));

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void Given_ShareOutOfRange_When_Importing_Then_InvalidCatalog(double share) =>
        AssertInvalid(CoverageCatalogVersion.Import("source", Reference, [new("A", "Un", (decimal)share)], [], "kc-admin", Now));

    [Theory]
    [InlineData("", "Libellé")]
    [InlineData("A", "")]
    public void Given_ServiceWithoutCodeOrLabel_When_Importing_Then_InvalidCatalog(string code, string label) =>
        AssertInvalid(CoverageCatalogVersion.Import("source", Reference, [new(code, label, 0.1m)], [], "kc-admin", Now));

    [Fact]
    public void Given_EmptyEstablishmentId_When_Importing_Then_InvalidCatalog() =>
        AssertInvalid(CoverageCatalogVersion.Import("source", Reference, Services(), [Guid.Empty], "kc-admin", Now));

    [Fact]
    public void Given_DuplicateEstablishmentId_When_Importing_Then_InvalidCatalog()
    {
        var id = Guid.NewGuid();
        AssertInvalid(CoverageCatalogVersion.Import("source", Reference, Services(), [id, id], "kc-admin", Now));
    }

    private static void AssertInvalid(Result<CoverageCatalogVersion> result)
    {
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("compliance.invalid_coverage_catalog");
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }
}
