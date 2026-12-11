using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Application.Queries.GetVerificationDocumentLink;
using Healthy.Compliance.Application.Queries.ListVerificationDocuments;
using Healthy.Compliance.Application.Tests.Support;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;

namespace Healthy.Compliance.Application.Tests.Queries;

public sealed class VerificationDocumentQueriesTests
{
    private static readonly Guid ProfessionalId = Guid.NewGuid();
    private static readonly Guid EstablishmentId = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IVerificationDocumentRepository> _repository = new();
    private readonly Mock<IDocumentStore> _store = new();
    private readonly Mock<IAdminAuditRepository> _audit = new();
    private readonly TimeProvider _clock = new FixedClock(Now);

    private static VerificationDocument Doc(string kind, Guid subject) =>
        VerificationDocument.Create(kind, subject, "a.pdf", "application/pdf", 10, $"documents/{Guid.NewGuid():N}", "kc-user").Value;

    private ListVerificationDocumentsQueryHandler List(Mock<IAccessGuard> guard, Mock<ICurrentUser> user, params VerificationDocument[] documents)
    {
        _repository.Setup(r => r.ListBySubjectAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyList<VerificationDocument>>(documents));
        _audit.Setup(a => a.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        return new ListVerificationDocumentsQueryHandler(guard.Object, user.Object, _repository.Object, _audit.Object, _clock);
    }

    private GetVerificationDocumentLinkQueryHandler Link(Mock<IAccessGuard> guard, Mock<ICurrentUser> user, VerificationDocument? document)
    {
        _repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(document is null ? Result.Failure<VerificationDocument>(Error.NotFound("Document", Guid.Empty)) : Result.Success(document));
        _store.Setup(s => s.GetReadUrlAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string key, TimeSpan life, CancellationToken _) => new DocumentReadLink($"https://store/{key}", Now.Add(life)));
        _audit.Setup(a => a.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        return new GetVerificationDocumentLinkQueryHandler(guard.Object, user.Object, _repository.Object, _store.Object, _audit.Object, _clock);
    }

    [Fact]
    public async Task Given_ProfessionalOwner_When_Listing_Then_DocumentsReturnedWithoutAuditEntry()
    {
        var handler = List(Fakes.Guard(selfProfessional: ProfessionalId), Fakes.User(), Doc("diploma", ProfessionalId));

        var result = await handler.HandleAsync(new ListVerificationDocumentsQuery(ProfessionalId), CancellationToken.None);

        result.Value.ShouldHaveSingleItem();
        _audit.Verify(a => a.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_EstablishmentAdminOfTheActiveEstablishment_When_Listing_Then_Allowed()
    {
        var handler = List(Fakes.Guard(activeEstablishment: EstablishmentId), Fakes.User(establishmentRoles: ["establishment_admin"]), Doc("establishment_authorisation", EstablishmentId));

        var result = await handler.HandleAsync(new ListVerificationDocumentsQuery(EstablishmentId), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_OtherProfessional_When_Listing_Then_OutOfScope()
    {
        var handler = List(Fakes.Guard(selfProfessional: Guid.NewGuid()), Fakes.User(), Doc("diploma", ProfessionalId));

        var result = await handler.HandleAsync(new ListVerificationDocumentsQuery(ProfessionalId), CancellationToken.None);

        result.Error.ShouldBe(AccessGuardErrors.OutOfScope);
        _repository.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("verifier")]
    [InlineData("platform_admin")]
    public async Task Given_PlatformReader_When_Listing_Then_ReadIsAuditedBeforeTheResponse(string role)
    {
        var handler = List(Fakes.Guard(), Fakes.User("kc-verifier", platformRoles: [role]), Doc("diploma", ProfessionalId));

        var result = await handler.HandleAsync(new ListVerificationDocumentsQuery(ProfessionalId), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _audit.Verify(a => a.AppendAsync(
            It.Is<AdminAuditEntry>(e => e.Action == "read-documents" && e.ActorId == "kc-verifier" && e.ActorRoles.Contains(role)
                && e.SubjectId == ProfessionalId.ToString() && e.SubjectKind == "professional" && e.OccurredAt == Now && e.SourceEventId == null),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_SupportRole_When_Listing_Then_OutOfScope()
    {
        var handler = List(Fakes.Guard(), Fakes.User(platformRoles: ["support"]), Doc("diploma", ProfessionalId));

        var result = await handler.HandleAsync(new ListVerificationDocumentsQuery(ProfessionalId), CancellationToken.None);

        result.Error.ShouldBe(AccessGuardErrors.OutOfScope);
    }

    [Fact]
    public async Task Given_AuditWriteFails_When_PlatformReaderLists_Then_NoDocumentIsReturned()
    {
        var handler = List(Fakes.Guard(), Fakes.User(platformRoles: ["verifier"]), Doc("diploma", ProfessionalId));
        _audit.Setup(a => a.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure(Error.Internal("down")));

        var result = await handler.HandleAsync(new ListVerificationDocumentsQuery(ProfessionalId), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ProfessionalOwner_When_GettingLink_Then_FiveMinuteLinkWithoutAudit()
    {
        var document = Doc("diploma", ProfessionalId);
        var handler = Link(Fakes.Guard(selfProfessional: ProfessionalId), Fakes.User(), document);

        var result = await handler.HandleAsync(new GetVerificationDocumentLinkQuery(document.Id), CancellationToken.None);

        result.Value.ExpiresAt.ShouldBe(Now.AddMinutes(5));
        _store.Verify(s => s.GetReadUrlAsync(document.ObjectKey, TimeSpan.FromMinutes(5), It.IsAny<CancellationToken>()), Times.Once);
        _audit.Verify(a => a.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_PlatformReader_When_GettingLink_Then_ReadIsAuditedBeforeTheLinkIsIssued()
    {
        var document = Doc("diploma", ProfessionalId);
        var order = new List<string>();
        var handler = Link(Fakes.Guard(), Fakes.User("kc-admin", platformRoles: ["platform_admin"]), document);
        _audit.Setup(a => a.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).Callback(() => order.Add("audit")).ReturnsAsync(Result.Success());
        _store.Setup(s => s.GetReadUrlAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("link")).ReturnsAsync(new DocumentReadLink("https://store/x", Now));

        var result = await handler.HandleAsync(new GetVerificationDocumentLinkQuery(document.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        order.ShouldBe(["audit", "link"]);
        _audit.Verify(a => a.AppendAsync(It.Is<AdminAuditEntry>(e => e.Action == "read-document" && e.SubjectKind == "document" && e.SubjectId == document.Id.ToString()), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_OtherProfessionalOrUnknownDocument_When_GettingLink_Then_SameNotFound()
    {
        var document = Doc("diploma", ProfessionalId);
        var stranger = Link(Fakes.Guard(selfProfessional: Guid.NewGuid()), Fakes.User(), document);
        var strangerResult = await stranger.HandleAsync(new GetVerificationDocumentLinkQuery(document.Id), CancellationToken.None);
        var missing = Link(Fakes.Guard(selfProfessional: ProfessionalId), Fakes.User(), null);
        var missingResult = await missing.HandleAsync(new GetVerificationDocumentLinkQuery(document.Id), CancellationToken.None);

        strangerResult.Error.Category.ShouldBe(ErrorCategory.NotFound);
        missingResult.Error.Category.ShouldBe(ErrorCategory.NotFound);
        strangerResult.Error.Code.ShouldBe(missingResult.Error.Code);
        _store.Verify(s => s.GetReadUrlAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class FixedClock(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }
}
