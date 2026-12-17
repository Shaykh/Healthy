using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Commands.RejectProfessional;
using Healthy.Staff.Application.Commands.SubmitProfessionalForVerification;
using Healthy.Staff.Application.Commands.SuspendProfessional;
using Healthy.Staff.Application.Commands.UpdateMyProfessionalProfile;
using Healthy.Staff.Application.Commands.VerifyProfessional;
using Healthy.Staff.Domain;
using Moq;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Platform;

/// <summary>Profil professionnel, soumission, vérification, refus et suspension (US-007, US-012, US-014 ; RG-010, RG-014, RG-015 ; D6, D10, D14).</summary>
public sealed class ProfessionalCommandTests
{
    private readonly PlatformFakes _fakes = new();

    private static UpdateMyProfessionalProfileCommand Profile(string profession = "medecin", params string[] specialties) =>
        new("Aya", "Kouassi", "female", profession, specialties.Length == 0 ? ["cardiologie"] : specialties, "CI-1234", null);

    private UpdateMyProfessionalProfileCommandHandler UpdateHandler() =>
        new(_fakes.Professionals.Object, _fakes.User.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    private void KnownReferentials(bool professionActive = true, bool specialtyActive = true)
    {
        _fakes.Professionals
            .Setup(p => p.GetReferentialsAsync("professions", It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, IReadOnlyCollection<string> codes, CancellationToken _) =>
                codes.Select(c => ReferentialProjection.Create("professions", c, professionActive, c == "medecin", PlatformFakes.Now)).ToList());
        _fakes.Professionals
            .Setup(p => p.GetReferentialsAsync("specialties", It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, IReadOnlyCollection<string> codes, CancellationToken _) =>
                codes.Select(c => ReferentialProjection.Create("specialties", c, specialtyActive, false, PlatformFakes.Now)).ToList());
    }

    [Fact]
    public async Task Given_FirstCall_When_UpdatingProfile_Then_ProfessionalIsCreatedAndRegisteredEventCarriesTheEmail()
    {
        KnownReferentials();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        var result = await UpdateHandler().HandleAsync(Profile(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.VerificationStatus.ShouldBe("draft");
        _fakes.Professionals.Verify(p => p.AddAsync(It.Is<Professional>(x => x.KeycloakUserId == "kc-user-1"), It.IsAny<CancellationToken>()), Times.Once);
        var registered = PlatformFakes.Events<ProfessionalRegisteredIntegrationEvent>(_fakes.Enqueued, "staff.professional-registered").Single();
        registered.Email.ShouldBe("dr.kouassi@example.org");
        registered.ProfessionalId.ShouldBe(result.Value.Id);
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_ExistingProfile_When_UpdatedAgain_Then_NoSecondRegisteredEvent()
    {
        KnownReferentials();
        var existing = PlatformFakes.DraftProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await UpdateHandler().HandleAsync(Profile(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _fakes.Enqueued.Select(e => e.RoutingKey).ShouldBe(["staff.professional-profile-changed"]);
    }

    [Fact]
    public async Task Given_FirstCall_When_UpdatingProfile_Then_ProfileChangedEventCarriesTheFullPublicStateWithoutEmail()
    {
        KnownReferentials();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        var result = await UpdateHandler().HandleAsync(Profile(), CancellationToken.None);

        var changed = PlatformFakes.Events<ProfessionalProfileChangedIntegrationEvent>(_fakes.Enqueued, "staff.professional-profile-changed").Single();
        changed.ProfessionalId.ShouldBe(result.Value.Id);
        changed.DisplayName.ShouldBe("Aya Kouassi");
        changed.Gender.ShouldBe("female");
        changed.Profession.ShouldBe("medecin");
        changed.SpecialtyCodes.ShouldBe(["cardiologie"]);
        changed.Bio.ShouldBeNull();
        changed.OccurredOn.ShouldBe(PlatformFakes.Now);
    }

    [Fact]
    public async Task Given_ExistingProfile_When_GenderBioAndSpecialtiesChange_Then_ProfileChangedEventCarriesTheNewState()
    {
        KnownReferentials();
        var existing = PlatformFakes.DraftProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        await UpdateHandler().HandleAsync(Profile("medecin", "pediatrie") with { Gender = "male", Bio = "Pediatre" }, CancellationToken.None);

        var changed = PlatformFakes.Events<ProfessionalProfileChangedIntegrationEvent>(_fakes.Enqueued, "staff.professional-profile-changed").Single();
        changed.Gender.ShouldBe("male");
        changed.Bio.ShouldBe("Pediatre");
        changed.SpecialtyCodes.ShouldBe(["pediatrie"]);
    }

    [Fact]
    public async Task Given_UnknownGender_When_UpdatingProfile_Then_TheProfileIsRefusedWithoutEvent()
    {
        KnownReferentials();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        var result = await UpdateHandler().HandleAsync(Profile() with { Gender = "other" }, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("staff.invalid_profile");
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_VerifiedOrPendingProfile_When_AVerifiedFieldChanges_Then_VerificationWithdrawnEventIsPublished(bool verified)
    {
        KnownReferentials();
        var existing = verified ? PlatformFakes.VerifiedProfessional() : PlatformFakes.PendingProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await UpdateHandler().HandleAsync(Profile("infirmier"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.VerificationStatus.ShouldBe("draft");
        var withdrawn = PlatformFakes.Events<ProfessionalVerificationWithdrawnIntegrationEvent>(_fakes.Enqueued, "staff.professional-verification-withdrawn").Single();
        withdrawn.ProfessionalId.ShouldBe(existing.Id);
        withdrawn.OccurredOn.ShouldBe(PlatformFakes.Now);
    }

    [Fact]
    public async Task Given_VerifiedProfile_When_OnlyTheBioChanges_Then_TheProfileStaysVerifiedWithoutEvent()
    {
        KnownReferentials();
        var existing = PlatformFakes.VerifiedProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await UpdateHandler().HandleAsync(Profile() with { Bio = "Nouvelle bio" }, CancellationToken.None);

        result.Value.VerificationStatus.ShouldBe("verified");
        _fakes.Enqueued.Select(e => e.RoutingKey).ShouldBe(["staff.professional-profile-changed"]);
    }

    [Fact]
    public async Task Given_DraftProfile_When_AVerifiedFieldChanges_Then_NoWithdrawnEvent()
    {
        KnownReferentials();
        var existing = PlatformFakes.DraftProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        await UpdateHandler().HandleAsync(Profile("infirmier"), CancellationToken.None);

        _fakes.Enqueued.Select(e => e.RoutingKey).ShouldBe(["staff.professional-profile-changed"]);
    }
    [Fact]
    public async Task Given_UnknownProfession_When_UpdatingProfile_Then_ReferentialCodeIsRefused()
    {
        _fakes.Professionals
            .Setup(p => p.GetReferentialsAsync("professions", It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        var result = await UpdateHandler().HandleAsync(Profile("astrologue"), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.invalid_referential_code");
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_InactiveSpecialtyAlreadyOnTheProfile_When_UpdatingProfile_Then_ItIsKept()
    {
        KnownReferentials(specialtyActive: false);
        var existing = PlatformFakes.DraftProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await UpdateHandler().HandleAsync(Profile("medecin", "cardiologie"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_InactiveNewSpecialty_When_UpdatingProfile_Then_ItIsRefused()
    {
        KnownReferentials(specialtyActive: false);
        var existing = PlatformFakes.DraftProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await UpdateHandler().HandleAsync(Profile("medecin", "pediatrie"), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.invalid_referential_code");
    }

    [Fact]
    public async Task Given_NoEmailAnywhere_When_RegisteringProfile_Then_EmailIsRequired()
    {
        KnownReferentials();
        _fakes.User.SetupGet(u => u.Email).Returns((string?)null);
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        var result = await UpdateHandler().HandleAsync(Profile(), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.email_required");
    }

    private SubmitProfessionalForVerificationCommandHandler SubmitHandler() =>
        new(_fakes.Professionals.Object, _fakes.User.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    private void Documents(Professional professional, params string[] kinds)
    {
        KnownReferentials();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(professional);
        _fakes.Professionals
            .Setup(p => p.GetDocumentsAsync(professional.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(kinds.Select(k => ProfessionalDocument.Create(Guid.NewGuid(), professional.Id, k)).ToList());
    }

    [Fact]
    public async Task Given_ThreeDocuments_When_Submitting_Then_StatusIsPendingAndSubmittedEventIsPublished()
    {
        var professional = PlatformFakes.DraftProfessional();
        Documents(professional, DocumentKinds.Diploma, DocumentKinds.OrderRegistration, DocumentKinds.Identity);

        var result = await SubmitHandler().HandleAsync(new SubmitProfessionalForVerificationCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.VerificationStatus.ShouldBe("pending");
        PlatformFakes.Events<ProfessionalSubmittedIntegrationEvent>(_fakes.Enqueued, "staff.professional-submitted").Single().ProfessionalId.ShouldBe(professional.Id);
    }

    [Fact]
    public async Task Given_MissingOrderRegistration_When_Submitting_Then_TheMissingPieceIsNamedAndNothingIsPublished()
    {
        var professional = PlatformFakes.DraftProfessional();
        Documents(professional, DocumentKinds.Diploma, DocumentKinds.Identity);

        var result = await SubmitHandler().HandleAsync(new SubmitProfessionalForVerificationCommand(), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.missing_document");
        result.Error.Message.ShouldContain("order_registration");
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_NoProfile_When_Submitting_Then_NotFound()
    {
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        var result = await SubmitHandler().HandleAsync(new SubmitProfessionalForVerificationCommand(), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    private VerifyProfessionalCommandHandler VerifyHandler() =>
        new(_fakes.Professionals.Object, _fakes.User.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    [Fact]
    public async Task Given_PendingProfessional_When_Verified_Then_VerifiedEventAndAuditAreWrittenInTheSameTransaction()
    {
        var professional = PlatformFakes.PendingProfessional();
        _fakes.Professionals.Setup(p => p.GetAsync(professional.Id, It.IsAny<CancellationToken>())).ReturnsAsync(professional);

        var result = await VerifyHandler().HandleAsync(new VerifyProfessionalCommand(professional.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var verified = PlatformFakes.Events<ProfessionalVerifiedIntegrationEvent>(_fakes.Enqueued, "staff.professional-verified").Single();
        verified.ProfessionalId.ShouldBe(professional.Id);
        verified.Profession.ShouldBe("medecin");
        verified.VerifiedBy.ShouldBe("kc-user-1");
        var audit = PlatformFakes.Events<StaffAdminActionRecordedIntegrationEvent>(_fakes.Enqueued, "staff.admin-action-recorded").Single();
        audit.Action.ShouldBe("verify");
        audit.SubjectKind.ShouldBe("professional");
        audit.SubjectId.ShouldBe(professional.Id.ToString());
        audit.ActorRoles.ShouldBe(["verifier"]);
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_SuspendedProfessional_When_Verified_Then_AuditActionIsLiftSuspension()
    {
        var professional = PlatformFakes.VerifiedProfessional();
        professional.Suspend("Plainte", null, PlatformFakes.Now);
        _fakes.Professionals.Setup(p => p.GetAsync(professional.Id, It.IsAny<CancellationToken>())).ReturnsAsync(professional);

        var result = await VerifyHandler().HandleAsync(new VerifyProfessionalCommand(professional.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        PlatformFakes.Events<StaffAdminActionRecordedIntegrationEvent>(_fakes.Enqueued, "staff.admin-action-recorded").Single().Action.ShouldBe("lift-suspension");
        PlatformFakes.Events<ProfessionalVerifiedIntegrationEvent>(_fakes.Enqueued, "staff.professional-verified").ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Given_UnknownProfessional_When_Verified_Then_NotFound()
    {
        _fakes.Professionals.Setup(p => p.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        var result = await VerifyHandler().HandleAsync(new VerifyProfessionalCommand(Guid.NewGuid()), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    private RejectProfessionalCommandHandler RejectHandler() =>
        new(_fakes.Professionals.Object, _fakes.User.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    [Fact]
    public async Task Given_NoReason_When_Rejecting_Then_ReasonIsRequiredAndNothingIsPublished()
    {
        var professional = PlatformFakes.PendingProfessional();
        _fakes.Professionals.Setup(p => p.GetAsync(professional.Id, It.IsAny<CancellationToken>())).ReturnsAsync(professional);

        var result = await RejectHandler().HandleAsync(new RejectProfessionalCommand(professional.Id, " "), CancellationToken.None);

        result.Error.Code.ShouldBe("verification.reason_required");
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_Reason_When_Rejecting_Then_RejectedEventAndAuditCarryTheReason()
    {
        var professional = PlatformFakes.PendingProfessional();
        _fakes.Professionals.Setup(p => p.GetAsync(professional.Id, It.IsAny<CancellationToken>())).ReturnsAsync(professional);

        var result = await RejectHandler().HandleAsync(new RejectProfessionalCommand(professional.Id, "Diplôme illisible"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.RejectionReason.ShouldBe("Diplôme illisible");
        PlatformFakes.Events<ProfessionalRejectedIntegrationEvent>(_fakes.Enqueued, "staff.professional-rejected").Single().Reason.ShouldBe("Diplôme illisible");
        var audit = PlatformFakes.Events<StaffAdminActionRecordedIntegrationEvent>(_fakes.Enqueued, "staff.admin-action-recorded").Single();
        (audit.Action, audit.Reason).ShouldBe(("reject", "Diplôme illisible"));
    }

    private SuspendProfessionalCommandHandler SuspendHandler() =>
        new(_fakes.Professionals.Object, _fakes.User.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    [Fact]
    public async Task Given_VerifiedProfessional_When_SuspendedWithCancellation_Then_EventCarriesTheOption()
    {
        var professional = PlatformFakes.VerifiedProfessional();
        _fakes.Professionals.Setup(p => p.GetAsync(professional.Id, It.IsAny<CancellationToken>())).ReturnsAsync(professional);

        var result = await SuspendHandler().HandleAsync(new SuspendProfessionalCommand(professional.Id, "Plainte", null, true), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.VerificationStatus.ShouldBe("suspended");
        var suspended = PlatformFakes.Events<ProfessionalSuspendedIntegrationEvent>(_fakes.Enqueued, "staff.professional-suspended").Single();
        (suspended.Reason, suspended.CancelUpcomingAppointments).ShouldBe(("Plainte", true));
        PlatformFakes.Events<StaffAdminActionRecordedIntegrationEvent>(_fakes.Enqueued, "staff.admin-action-recorded").Single().Action.ShouldBe("suspend");
    }

    [Fact]
    public async Task Given_NoReason_When_Suspending_Then_ReasonIsRequired()
    {
        var professional = PlatformFakes.VerifiedProfessional();
        _fakes.Professionals.Setup(p => p.GetAsync(professional.Id, It.IsAny<CancellationToken>())).ReturnsAsync(professional);

        var result = await SuspendHandler().HandleAsync(new SuspendProfessionalCommand(professional.Id, "", null, false), CancellationToken.None);

        result.Error.Code.ShouldBe("verification.reason_required");
    }
}
