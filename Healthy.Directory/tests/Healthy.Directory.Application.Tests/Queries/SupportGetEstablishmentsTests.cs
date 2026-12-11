using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Queries.SupportGetEstablishments;
using Moq;
using Shouldly;

namespace Healthy.Directory.Application.Tests.Queries;

/// <summary>Noms des établissements pour l'assistance (<c>supportGetEstablishments</c>, POL-193, RCT-12-21) : validation de <c>ids</c> et lecture par le lecteur « système ».</summary>
public sealed class SupportGetEstablishmentsTests
{
    private readonly Mock<IAdminEstablishmentSearchReader> _reader = new();

    private static string Ids(int count) => string.Join(",", Enumerable.Range(1, count).Select(i => new Guid(i, 0, 0, new byte[8]).ToString()));

    [Theory]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(",", false)]
    [InlineData("not-a-guid", false)]
    [InlineData("3f2b8c1e-0000-4000-8000-000000000001,oops", false)]
    [InlineData("3f2b8c1e-0000-4000-8000-000000000001,", false)]
    [InlineData("3f2b8c1e-0000-4000-8000-000000000001", true)]
    [InlineData(" 3f2b8c1e-0000-4000-8000-000000000001 , 3f2b8c1e-0000-4000-8000-000000000002 ", true)]
    public void Given_Ids_When_Validating_Then_OnlyOneOrMoreValidUuidsAreAccepted(string ids, bool valid)
    {
        new SupportGetEstablishmentsQueryValidator().Validate(new SupportGetEstablishmentsQuery(ids)).IsValid.ShouldBe(valid);
    }

    [Fact]
    public void Given_NullIds_When_Validating_Then_ItIsRefused()
    {
        new SupportGetEstablishmentsQueryValidator().Validate(new SupportGetEstablishmentsQuery(null!)).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Given_IdsAroundTheUpperBound_When_Validating_Then_50AreAcceptedAnd51Refused()
    {
        var validator = new SupportGetEstablishmentsQueryValidator();

        validator.Validate(new SupportGetEstablishmentsQuery(Ids(50))).IsValid.ShouldBeTrue();
        validator.Validate(new SupportGetEstablishmentsQuery(Ids(51))).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Given_DuplicatedIds_When_Validating_Then_TheyAreDeduplicatedBeforeCounting()
    {
        var one = new Guid(1, 0, 0, new byte[8]).ToString();

        new SupportGetEstablishmentsQueryValidator().Validate(new SupportGetEstablishmentsQuery(string.Join(",", Enumerable.Repeat(one, 60)))).IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_IdsWithDuplicates_When_Getting_Then_TheReaderReceivesTheDistinctIdentifiersAndUnknownOnesAreAbsent()
    {
        var known = new EstablishmentSummaryResponse(new Guid(1, 0, 0, new byte[8]), "Clinique Sainte-Marie", "clinic", "published");
        var unknown = new Guid(2, 0, 0, new byte[8]);
        IReadOnlyCollection<Guid>? received = null;
        _reader.Setup(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyCollection<Guid>, CancellationToken>((ids, _) => received = ids)
            .ReturnsAsync([known]);

        var result = await new SupportGetEstablishmentsQueryHandler(_reader.Object)
            .HandleAsync(new SupportGetEstablishmentsQuery($"{known.Id}, {unknown},{known.Id.ToString().ToUpperInvariant()}"), CancellationToken.None);

        result.Value.ShouldBe([known]);
        received.ShouldNotBeNull();
        received.ShouldBe([known.Id, unknown]);
        _reader.Verify(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_NoKnownEstablishment_When_Getting_Then_TheListIsEmptyAndNotAnError()
    {
        _reader.Setup(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var result = await new SupportGetEstablishmentsQueryHandler(_reader.Object)
            .HandleAsync(new SupportGetEstablishmentsQuery(Guid.NewGuid().ToString()), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeEmpty();
    }
}
