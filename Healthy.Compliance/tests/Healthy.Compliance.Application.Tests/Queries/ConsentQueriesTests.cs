using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Application.Queries.GetConsentRequirements;
using Healthy.Compliance.Application.Queries.ListMyConsents;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;

namespace Healthy.Compliance.Application.Tests.Queries;

public sealed class ConsentQueriesTests
{
    private static readonly Guid Me = Guid.NewGuid();
    private static readonly Guid Child = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IAccessGuard> _guard = new();
    private readonly Mock<ICurrentUser> _user = new();
    private readonly Mock<IConsentRepository> _repository = new();
    private readonly Mock<IConsentCatalog> _catalog = new();

    public ConsentQueriesTests()
    {
        _user.SetupGet(u => u.PatientId).Returns(Me);
        _guard.Setup(g => g.IsSelfOrGuardianAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => id == Me || id == Child ? Result.Success() : Result.Failure(AccessGuardErrors.OutOfScope));
        var current = new List<ConsentRequirementOption>
        {
            new() { Kind = "terms_of_use", Version = "2026-12", Required = true, Text = "T" },
            new() { Kind = "data_processing", Version = "2026-12", Required = true, Text = "D" }
        };
        _catalog.SetupGet(c => c.Current).Returns(current);
        _catalog.Setup(c => c.VersionOf(It.IsAny<string>())).Returns((string k) => current.FirstOrDefault(r => r.Kind == k)?.Version);
    }

    private ListMyConsentsQueryHandler List() => new(_guard.Object, _user.Object, _repository.Object, _catalog.Object);

    private void Has(Guid patient, params Consent[] consents) =>
        _repository.Setup(r => r.ListByPatientAsync(patient, It.IsAny<CancellationToken>())).ReturnsAsync(consents);

    private static Consent Granted(Guid patient, string kind, string version = "2026-12") => Consent.Grant(patient, kind, version, patient, Now).Value;

    [Fact]
    public async Task Given_BothRequiredConsentsActive_When_Listing_Then_Complete()
    {
        Has(Me, Granted(Me, "terms_of_use"), Granted(Me, "data_processing"));

        var result = await List().HandleAsync(new ListMyConsentsQuery(null), CancellationToken.None);

        result.Value.ConsentsComplete.ShouldBeTrue();
        result.Value.PatientId.ShouldBe(Me);
        result.Value.Items.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_OneRequiredConsentRevoked_When_Listing_Then_NotCompleteButHistoryKept()
    {
        var terms = Granted(Me, "terms_of_use");
        terms.Revoke(Now.AddDays(1));
        Has(Me, terms, Granted(Me, "data_processing"));

        var result = await List().HandleAsync(new ListMyConsentsQuery(null), CancellationToken.None);

        result.Value.ConsentsComplete.ShouldBeFalse();
        result.Value.Items.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_ConsentOfAStaleVersion_When_Listing_Then_NotComplete()
    {
        Has(Me, Granted(Me, "terms_of_use", "2025-01"), Granted(Me, "data_processing"));

        (await List().HandleAsync(new ListMyConsentsQuery(null), CancellationToken.None)).Value.ConsentsComplete.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_DependentInScope_When_Listing_Then_TheirConsents()
    {
        Has(Child, Granted(Child, "terms_of_use"));

        var result = await List().HandleAsync(new ListMyConsentsQuery(Child), CancellationToken.None);

        result.Value.PatientId.ShouldBe(Child);
        result.Value.ConsentsComplete.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_PatientOutOfScope_When_Listing_Then_NotFound()
    {
        var result = await List().HandleAsync(new ListMyConsentsQuery(Guid.NewGuid()), CancellationToken.None);

        result.Error.ShouldBe(AccessGuardErrors.OutOfScope);
    }

    [Fact]
    public async Task Given_CurrentTexts_When_GettingRequirements_Then_TheyAreReturned()
    {
        var result = await new GetConsentRequirementsQueryHandler(_catalog.Object).HandleAsync(new GetConsentRequirementsQuery(), CancellationToken.None);

        result.Value.Items.Select(i => (i.Kind, i.Version, i.Required, i.Text)).ShouldBe([("terms_of_use", "2026-12", true, "T"), ("data_processing", "2026-12", true, "D")]);
    }
}
