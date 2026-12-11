using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Queries.AdminSearchEstablishments;
using Moq;
using Shouldly;

namespace Healthy.Directory.Application.Tests.Queries;

/// <summary>Recherche des établissements par l'administrateur de plateforme (<c>adminSearchEstablishments</c>, POL-192, RCT-12-20) : validation de <c>q</c> et lecture par le lecteur « système ».</summary>
public sealed class AdminSearchEstablishmentsTests
{
    private readonly Mock<IAdminEstablishmentSearchReader> _reader = new();

    [Theory]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("a", false)]
    [InlineData(" a ", false)]
    [InlineData("ab", true)]
    [InlineData(" ab ", true)]
    public void Given_Term_When_Validating_Then_TwoCharactersAreRequiredAfterTrimming(string term, bool valid)
    {
        new AdminSearchEstablishmentsQueryValidator().Validate(new AdminSearchEstablishmentsQuery(term)).IsValid.ShouldBe(valid);
    }

    [Fact]
    public void Given_TermsAroundTheUpperBound_When_Validating_Then_100CharactersAreAcceptedAnd101Refused()
    {
        var validator = new AdminSearchEstablishmentsQueryValidator();

        validator.Validate(new AdminSearchEstablishmentsQuery(new string('a', 100))).IsValid.ShouldBeTrue();
        validator.Validate(new AdminSearchEstablishmentsQuery(new string('a', 101))).IsValid.ShouldBeFalse();
        validator.Validate(new AdminSearchEstablishmentsQuery(" " + new string('a', 100) + " ")).IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_PublishedEstablishmentMatching_When_Searching_Then_ItIsReturnedAndTheTermIsTrimmedWithTheLimitOf20()
    {
        var published = new EstablishmentSummaryResponse(Guid.NewGuid(), "Clinique Sainte-Marie", "clinic", "published");
        _reader.Setup(r => r.SearchAsync("sainte", 20, It.IsAny<CancellationToken>())).ReturnsAsync([published]);

        var result = await new AdminSearchEstablishmentsQueryHandler(_reader.Object).HandleAsync(new AdminSearchEstablishmentsQuery("  Sainte "), CancellationToken.None);

        result.Value.ShouldBe([published]);
        _reader.Verify(r => r.SearchAsync("sainte", 20, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_NoMatch_When_Searching_Then_TheListIsEmpty()
    {
        _reader.Setup(r => r.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var result = await new AdminSearchEstablishmentsQueryHandler(_reader.Object).HandleAsync(new AdminSearchEstablishmentsQuery("nothing"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeEmpty();
    }
}
