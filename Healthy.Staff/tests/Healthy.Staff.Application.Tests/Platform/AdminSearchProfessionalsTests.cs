using Healthy.Staff.Application.Queries.AdminSearchProfessionals;
using Healthy.Staff.Domain;
using Moq;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Platform;

/// <summary>Recherche des professionnels par l'administrateur de plateforme (<c>adminSearchProfessionals</c>, POL-192, RCT-12-20) : validation de <c>q</c> et projection.</summary>
public sealed class AdminSearchProfessionalsTests
{
    private readonly PlatformFakes _fakes = new();

    private AdminSearchProfessionalsQueryHandler Handler() => new(_fakes.Professionals.Object);

    [Theory]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("a", false)]
    [InlineData(" a ", false)]
    [InlineData("ab", true)]
    [InlineData(" ab ", true)]
    public void Given_Term_When_Validating_Then_TwoCharactersAreRequiredAfterTrimming(string term, bool valid)
    {
        new AdminSearchProfessionalsQueryValidator().Validate(new AdminSearchProfessionalsQuery(term)).IsValid.ShouldBe(valid);
    }

    [Fact]
    public void Given_TermsAroundTheUpperBound_When_Validating_Then_100CharactersAreAcceptedAnd101Refused()
    {
        var validator = new AdminSearchProfessionalsQueryValidator();

        validator.Validate(new AdminSearchProfessionalsQuery(new string('a', 100))).IsValid.ShouldBeTrue();
        validator.Validate(new AdminSearchProfessionalsQuery(new string('a', 101))).IsValid.ShouldBeFalse();
        validator.Validate(new AdminSearchProfessionalsQuery(" " + new string('a', 100) + " ")).IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_VerifiedProfessionalMatching_When_Searching_Then_ItIsReturnedWithItsRealStatusAndTheTermIsTrimmedWithTheLimitOf20()
    {
        var professional = PlatformFakes.VerifiedProfessional();
        _fakes.Professionals.Setup(p => p.SearchAsync("kouassi", 20, It.IsAny<CancellationToken>())).ReturnsAsync([professional]);

        var result = await Handler().HandleAsync(new AdminSearchProfessionalsQuery("  Kouassi "), CancellationToken.None);

        var summary = result.Value.Single();
        (summary.Id, summary.FirstName, summary.LastName, summary.Email, summary.Profession, summary.VerificationStatus)
            .ShouldBe((professional.Id, "Aya", "Kouassi", "dr.kouassi@example.org", "medecin", "verified"));
        _fakes.Professionals.Verify(p => p.SearchAsync("kouassi", 20, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_NoMatch_When_Searching_Then_TheListIsEmptyAndNothingIsAudited()
    {
        _fakes.Professionals.Setup(p => p.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var result = await Handler().HandleAsync(new AdminSearchProfessionalsQuery("nobody"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeEmpty();
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_SuspendedAndDraftProfessionals_When_Searching_Then_EachKeepsItsOwnStatusCode()
    {
        var suspended = PlatformFakes.VerifiedProfessional();
        suspended.Suspend("fraud", null, PlatformFakes.Now);
        var draft = PlatformFakes.DraftProfessional(keycloakUserId: "kc-user-2");
        _fakes.Professionals.Setup(p => p.SearchAsync("aya", 20, It.IsAny<CancellationToken>())).ReturnsAsync([suspended, draft]);

        var result = await Handler().HandleAsync(new AdminSearchProfessionalsQuery("aya"), CancellationToken.None);

        result.Value.Select(s => s.VerificationStatus).ShouldBe(["suspended", "draft"]);
    }
}
