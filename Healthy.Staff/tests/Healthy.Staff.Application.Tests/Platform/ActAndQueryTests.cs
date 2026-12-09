using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Commands.CreateAct;
using Healthy.Staff.Application.Commands.UpdateAct;
using Healthy.Staff.Application.Queries.GetMyProfessionalProfile;
using Healthy.Staff.Application.Queries.GetProfessionalForVerification;
using Healthy.Staff.Application.Queries.ListActs;
using Healthy.Staff.Application.Queries.ListMembers;
using Healthy.Staff.Application.Queries.ListPendingProfessionalVerifications;
using Healthy.Staff.Application.Queries.SupportSearchProfessionals;
using Healthy.Staff.Domain;
using Moq;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Platform;

/// <summary>Actes (RG-018, D13) et requêtes de la plateforme (listes, dossier de vérification, support : US-016, RG-019).</summary>
public sealed class ActAndQueryTests
{
    private readonly PlatformFakes _fakes = new();
    private static readonly Guid ProfessionalId = Guid.NewGuid();

    public ActAndQueryTests()
    {
        // Par défaut, le professionnel des actes est praticien actif de l'établissement (RG-018) ; les tests de refus surchargent cette configuration.
        _fakes.Memberships.Setup(m => m.FindOpenByProfessionalAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => Membership.CreateActive(PlatformFakes.Establishment, id, "practitioner@example.org", ["practitioner"], false, PlatformFakes.Now));
    }

    private CreateActCommandHandler CreateHandler() => new(_fakes.Acts.Object, _fakes.Memberships.Object, _fakes.Guard.Object, _fakes.Context.Object, _fakes.Outbox, _fakes.UnitOfWork.Object);

    private UpdateActCommandHandler UpdateHandler() => new(_fakes.Acts.Object, _fakes.Memberships.Object, _fakes.Guard.Object, _fakes.Context.Object, _fakes.Outbox, _fakes.UnitOfWork.Object);

    [Fact]
    public async Task Given_25MinutesAt15000_When_CreatingAct_Then_ActIsStoredAndActChangedIsPublished()
    {
        var result = await CreateHandler().HandleAsync(new CreateActCommand(ProfessionalId, "Consultation", 25, 15000, 0, true, true), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        (result.Value.DurationMinutes, result.Value.FeeXof).ShouldBe((25, 15000));
        var changed = PlatformFakes.Events<ActChangedIntegrationEvent>(_fakes.Enqueued, "staff.act-changed").Single();
        (changed.ProfessionalId, changed.Label, changed.DurationMinutes, changed.FeeXof, changed.OnlineBooking, changed.Deleted)
            .ShouldBe((ProfessionalId, "Consultation", 25, 15000, true, false));
        changed.EstablishmentId.ShouldBe(PlatformFakes.Establishment);
        _fakes.Guard.Verify(g => g.IsOwnAgenda(ProfessionalId), Times.Once);
    }

    [Fact]
    public async Task Given_7Minutes_When_CreatingAct_Then_ActDurationInvalid()
    {
        var result = await CreateHandler().HandleAsync(new CreateActCommand(ProfessionalId, "Consultation", 7, 15000, 0, false, true), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.act_duration_invalid");
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AgendaOfAnotherProfessional_When_CreatingAct_Then_OutOfScope()
    {
        _fakes.Guard.Setup(g => g.IsOwnAgenda(ProfessionalId)).Returns(Result.Failure(AccessGuardErrors.OutOfScope));

        var result = await CreateHandler().HandleAsync(new CreateActCommand(ProfessionalId, "Consultation", 30, 1000, 0, false, true), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        _fakes.Acts.Verify(a => a.AddAsync(It.IsAny<Act>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("secretary")]
    [InlineData("establishment_admin")]
    public async Task Given_ProfessionalWithoutThePractitionerRole_When_CreatingAct_Then_NotFoundAndNothingIsWritten(string role)
    {
        _fakes.Memberships.Setup(m => m.FindOpenByProfessionalAsync(ProfessionalId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Membership.CreateActive(PlatformFakes.Establishment, ProfessionalId, "a@b.ci", [role], false, PlatformFakes.Now));

        var result = await CreateHandler().HandleAsync(new CreateActCommand(ProfessionalId, "Consultation", 30, 1000, 0, false, true), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        result.Error.Code.ShouldBe("staff.act_professional_not_practitioner");
        _fakes.Acts.Verify(a => a.AddAsync(It.IsAny<Act>(), It.IsAny<CancellationToken>()), Times.Never);
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ProfessionalWithoutMembership_When_CreatingAct_Then_NotFound()
    {
        _fakes.Memberships.Setup(m => m.FindOpenByProfessionalAsync(ProfessionalId, It.IsAny<CancellationToken>())).ReturnsAsync((Membership?)null);

        var result = await CreateHandler().HandleAsync(new CreateActCommand(ProfessionalId, "Consultation", 30, 1000, 0, false, true), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task Given_NewProfessionalWithoutThePractitionerRole_When_UpdatingAct_Then_NotFoundAndTheActIsUnchanged()
    {
        var act = Act.Create(PlatformFakes.Establishment, ProfessionalId, "Consultation", 30, 1000, 0, false, true).Value;
        _fakes.Acts.Setup(a => a.GetAsync(act.Id, It.IsAny<CancellationToken>())).ReturnsAsync(act);
        var other = Guid.NewGuid();
        _fakes.Memberships.Setup(m => m.FindOpenByProfessionalAsync(other, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Membership.CreateActive(PlatformFakes.Establishment, other, "o@b.ci", ["secretary"], false, PlatformFakes.Now));

        var result = await UpdateHandler().HandleAsync(new UpdateActCommand(act.Id, other, "Suivi", 45, 2000, 0, true, true), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        act.ProfessionalId.ShouldBe(ProfessionalId);
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ExistingAct_When_Updating_Then_ValuesChangeAndEventIsPublished()
    {
        var act = Act.Create(PlatformFakes.Establishment, ProfessionalId, "Consultation", 30, 1000, 0, false, true).Value;
        _fakes.Acts.Setup(a => a.GetAsync(act.Id, It.IsAny<CancellationToken>())).ReturnsAsync(act);

        var result = await UpdateHandler().HandleAsync(new UpdateActCommand(act.Id, ProfessionalId, "Suivi", 45, 2000, 0, true, true), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        act.Label.ShouldBe("Suivi");
        PlatformFakes.Events<ActChangedIntegrationEvent>(_fakes.Enqueued, "staff.act-changed").Single().DurationMinutes.ShouldBe(45);
    }

    [Fact]
    public async Task Given_ActOfAnotherEstablishment_When_Updating_Then_NotFound()
    {
        _fakes.Acts.Setup(a => a.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((Act?)null);

        var result = await UpdateHandler().HandleAsync(new UpdateActCommand(Guid.NewGuid(), ProfessionalId, "x", 30, 1, 0, false, true), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task Given_ActOfAnotherPractitioner_When_Updating_Then_OutOfScope()
    {
        var act = Act.Create(PlatformFakes.Establishment, ProfessionalId, "Consultation", 30, 1000, 0, false, true).Value;
        _fakes.Acts.Setup(a => a.GetAsync(act.Id, It.IsAny<CancellationToken>())).ReturnsAsync(act);
        _fakes.Guard.Setup(g => g.IsOwnAgenda(ProfessionalId)).Returns(Result.Failure(AccessGuardErrors.OutOfScope));

        var result = await UpdateHandler().HandleAsync(new UpdateActCommand(act.Id, ProfessionalId, "x", 30, 1, 0, false, true), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        act.Label.ShouldBe("Consultation");
    }

    [Fact]
    public async Task Given_ActsInTheEstablishment_When_Listing_Then_TheyAreMapped()
    {
        var act = Act.Create(PlatformFakes.Establishment, ProfessionalId, "Consultation", 30, 1000, 200, true, true).Value;
        _fakes.Acts.Setup(a => a.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([act]);

        var result = await new ListActsQueryHandler(_fakes.Acts.Object, _fakes.Guard.Object, _fakes.Context.Object).HandleAsync(new ListActsQuery(), CancellationToken.None);

        result.Value.Single().DepositXof.ShouldBe(200);
    }

    [Fact]
    public async Task Given_NoProfile_When_GettingMyProfile_Then_NotFound()
    {
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        var result = await new GetMyProfessionalProfileQueryHandler(_fakes.Professionals.Object, _fakes.User.Object).HandleAsync(new GetMyProfessionalProfileQuery(), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.professional_not_found");
    }

    [Fact]
    public async Task Given_RejectedProfile_When_GettingMyProfile_Then_ReasonAndDocumentsAreReturned()
    {
        var professional = PlatformFakes.PendingProfessional();
        professional.Reject("Diplôme illisible", PlatformFakes.Now);
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(professional);
        _fakes.Professionals.Setup(p => p.GetDocumentsAsync(professional.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([ProfessionalDocument.Create(Guid.NewGuid(), professional.Id, "diploma")]);

        var result = await new GetMyProfessionalProfileQueryHandler(_fakes.Professionals.Object, _fakes.User.Object).HandleAsync(new GetMyProfessionalProfileQuery(), CancellationToken.None);

        result.Value.RejectionReason.ShouldBe("Diplôme illisible");
        result.Value.Documents.Single().Kind.ShouldBe("diploma");
    }

    [Fact]
    public async Task Given_PendingProfessionals_When_Listing_Then_SummariesCarryDocumentIds()
    {
        var professional = PlatformFakes.PendingProfessional();
        var documentId = Guid.NewGuid();
        _fakes.Professionals.Setup(p => p.ListPendingAsync(1, 20, It.IsAny<CancellationToken>())).ReturnsAsync(([professional], 1));
        _fakes.Professionals.Setup(p => p.GetDocumentsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([ProfessionalDocument.Create(documentId, professional.Id, "diploma")]);

        var result = await new ListPendingProfessionalVerificationsQueryHandler(_fakes.Professionals.Object)
            .HandleAsync(new ListPendingProfessionalVerificationsQuery(1, 20), CancellationToken.None);

        var item = result.Value.Items.Single();
        item.SubjectKind.ShouldBe("professional");
        item.DisplayName.ShouldBe("Aya Kouassi");
        item.DocumentIds.ShouldBe([documentId]);
        result.Value.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Given_UnknownProfessional_When_GettingVerificationFile_Then_NotFound()
    {
        _fakes.Professionals.Setup(p => p.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        var result = await new GetProfessionalForVerificationQueryHandler(_fakes.Professionals.Object)
            .HandleAsync(new GetProfessionalForVerificationQuery(Guid.NewGuid()), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    private SupportSearchProfessionalsQueryHandler SupportHandler() =>
        new(_fakes.Professionals.Object, _fakes.Memberships.Object, _fakes.User.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    [Fact]
    public async Task Given_KnownEmail_When_SupportSearches_Then_AdministrativeFieldsAreReturnedAndTheViewIsAudited()
    {
        var professional = PlatformFakes.VerifiedProfessional();
        var membership = Membership.CreateActive(PlatformFakes.Establishment, professional.Id, "dr.kouassi@example.org", ["establishment_admin"], false, PlatformFakes.Now);
        _fakes.User.SetupGet(u => u.PlatformRoles).Returns(new HashSet<string> { "support" });
        _fakes.Professionals.Setup(p => p.FindByEmailAsync("dr.kouassi@example.org", It.IsAny<CancellationToken>())).ReturnsAsync([professional]);
        _fakes.Memberships.Setup(m => m.GetLinksAsync(professional.Id, It.IsAny<CancellationToken>())).ReturnsAsync([MembershipLink.From(membership)]);

        var result = await SupportHandler().HandleAsync(new SupportSearchProfessionalsQuery(" Dr.Kouassi@Example.org "), CancellationToken.None);

        var account = result.Value.Single();
        (account.Email, account.VerificationStatus, account.Profession).ShouldBe(("dr.kouassi@example.org", "verified", "medecin"));
        account.Memberships.Single().Roles.ShouldBe(["establishment_admin"]);
        var audit = PlatformFakes.Events<StaffAdminActionRecordedIntegrationEvent>(_fakes.Enqueued, "staff.admin-action-recorded").Single();
        (audit.Action, audit.SubjectKind, audit.SubjectId).ShouldBe(("support-view", "professional", professional.Id.ToString()));
        audit.ActorRoles.ShouldBe(["support"]);
        audit.Reason.ShouldBeNull();
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_UnknownEmail_When_SupportSearches_Then_EmptyListAndTheConsultationIsStillAuditedWithoutTheAddress()
    {
        _fakes.Professionals.Setup(p => p.FindByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var result = await SupportHandler().HandleAsync(new SupportSearchProfessionalsQuery("nobody@example.org"), CancellationToken.None);

        result.Value.ShouldBeEmpty();
        var audit = PlatformFakes.Events<StaffAdminActionRecordedIntegrationEvent>(_fakes.Enqueued, "staff.admin-action-recorded").Single();
        audit.SubjectId.ShouldBe("none");
        (audit.Reason ?? string.Empty).ShouldNotContain("nobody");
    }

    [Fact]
    public async Task Given_MembersOfTheEstablishment_When_Listing_Then_ExpiredInvitationsAreFlagged()
    {
        var old = Membership.Invite(PlatformFakes.Establishment, "old@example.org", ["secretary"], null, false, "h", "kc", PlatformFakes.Now.AddDays(-9)).Value;
        var active = Membership.CreateActive(PlatformFakes.Establishment, Guid.NewGuid(), "a@example.org", ["establishment_admin"], false, PlatformFakes.Now);
        _fakes.Memberships.Setup(m => m.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([active, old]);

        var result = await new ListMembersQueryHandler(_fakes.Memberships.Object, _fakes.Guard.Object, _fakes.Context.Object, _fakes.Time)
            .HandleAsync(new ListMembersQuery(), CancellationToken.None);

        result.Value.Select(m => m.Status).ShouldBe(["active", "expired"]);
    }
}
