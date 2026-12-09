using Healthy.Directory.Application.Queries.GetEstablishment;
using Healthy.Directory.Application.Queries.GetMyEstablishments;
using Healthy.Directory.Application.Queries.ListReferentials;
using Healthy.Directory.Application.Tests.Helpers;
using Healthy.Directory.Domain;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;

namespace Healthy.Directory.Application.Tests.Queries;

/// <summary>Handlers de requête : portée de l'établissement actif, « mes établissements » et visibilité des entrées désactivées.</summary>
public sealed class QueryTests
{
    private readonly Fakes _fakes = new();

    [Fact]
    public async Task Given_AnotherActiveEstablishment_When_GettingAnEstablishment_Then_OutOfScopeIs404()
    {
        _fakes.Guard.Setup(g => g.IsActiveEstablishment(It.IsAny<Guid>())).Returns(Result.Failure(AccessGuardErrors.OutOfScope));
        var handler = new GetEstablishmentQueryHandler(_fakes.Repository.Object, _fakes.Guard.Object);

        var result = await handler.HandleAsync(new GetEstablishmentQuery(Guid.NewGuid()), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        _fakes.Repository.Verify(r => r.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_VerifiedEstablishmentWithoutPractitioner_When_Getting_Then_PublicationBlockersAreListed()
    {
        var verified = Fakes.Verified();
        _fakes.Repository.Setup(r => r.GetAsync(verified.Id, It.IsAny<CancellationToken>())).ReturnsAsync(verified);
        _fakes.Repository.Setup(r => r.CountVerifiedActivePractitionersAsync(verified.Id, It.IsAny<CancellationToken>())).ReturnsAsync(0);
        var handler = new GetEstablishmentQueryHandler(_fakes.Repository.Object, _fakes.Guard.Object);

        var result = await handler.HandleAsync(new GetEstablishmentQuery(verified.Id), CancellationToken.None);

        result.Value.PublicationBlockers.ShouldBe(["no_verified_practitioner"]);
    }

    [Fact]
    public async Task Given_ClaimWithTwoEstablishmentsOneUnknown_When_GettingMine_Then_EachIsReadUnderItsOwnContextAndTheUnknownIsSkipped()
    {
        var known = Fakes.Draft();
        _fakes.Repository.Setup(r => r.GetAsync(known.Id, It.IsAny<CancellationToken>())).ReturnsAsync(known);
        var unknown = Guid.NewGuid();
        var handler = new GetMyEstablishmentsQueryHandler(_fakes.Repository.Object, _fakes.Context.Object);

        var result = await handler.HandleAsync(new GetMyEstablishmentsQuery([known.Id, unknown, known.Id]), CancellationToken.None);

        result.Value.Select(e => e.Id).ShouldBe([known.Id]);
        _fakes.ContextsUsed.ShouldBe([known.Id, unknown]);
    }

    [Fact]
    public async Task Given_AnonymousCaller_When_ListingWithInactive_Then_OnlyActiveEntriesAreRequested()
    {
        _fakes.User.SetupGet(u => u.IsAuthenticated).Returns(false);
        _fakes.Referentials.Setup(r => r.ListAsync(ReferentialKinds.Specialties, false, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var handler = new ListReferentialsQueryHandler(_fakes.Referentials.Object, _fakes.User.Object);

        var result = await handler.HandleAsync(new ListReferentialsQuery(ReferentialKinds.Specialties, IncludeInactive: true), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _fakes.Referentials.Verify(r => r.ListAsync(ReferentialKinds.Specialties, true, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_PlatformRole_When_ListingWithInactive_Then_InactiveEntriesAreRequested()
    {
        _fakes.Referentials.Setup(r => r.ListAsync(ReferentialKinds.Specialties, true, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var handler = new ListReferentialsQueryHandler(_fakes.Referentials.Object, _fakes.User.Object);

        await handler.HandleAsync(new ListReferentialsQuery(ReferentialKinds.Specialties, IncludeInactive: true), CancellationToken.None);

        _fakes.Referentials.Verify(r => r.ListAsync(ReferentialKinds.Specialties, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_UnknownKind_When_Listing_Then_NotFound()
    {
        var handler = new ListReferentialsQueryHandler(_fakes.Referentials.Object, _fakes.User.Object);

        var result = await handler.HandleAsync(new ListReferentialsQuery("colours", false), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }
}
