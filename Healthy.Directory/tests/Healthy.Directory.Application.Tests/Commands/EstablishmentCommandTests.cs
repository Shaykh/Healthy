using Healthy.Directory.Application.Commands.CreateEstablishment;
using Healthy.Directory.Application.Commands.RejectEstablishment;
using Healthy.Directory.Application.Commands.SubmitEstablishment;
using Healthy.Directory.Application.Commands.SuspendEstablishment;
using Healthy.Directory.Application.Commands.UpdateEstablishment;
using Healthy.Directory.Application.Commands.VerifyEstablishment;
using Healthy.Directory.Application.Tests.Helpers;
using Healthy.Directory.Domain;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Directory;
using Moq;
using Shouldly;

namespace Healthy.Directory.Application.Tests.Commands;

/// <summary>Handlers de commande sur l'établissement : contexte, outbox, ABAC et transitions.</summary>
public sealed class EstablishmentCommandTests
{
    private readonly Fakes _fakes = new();

    private VerifyEstablishmentCommandHandler VerifyHandler() =>
        new(_fakes.Repository.Object, _fakes.User.Object, _fakes.Context.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Projector.Object, _fakes.Time);

    private RejectEstablishmentCommandHandler RejectHandler() =>
        new(_fakes.Repository.Object, _fakes.User.Object, _fakes.Context.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    private SuspendEstablishmentCommandHandler SuspendHandler() =>
        new(_fakes.Repository.Object, _fakes.User.Object, _fakes.Context.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Projector.Object, _fakes.Time);

    private CreateEstablishmentCommandHandler CreateHandler() =>
        new(_fakes.Repository.Object, _fakes.User.Object, _fakes.Context.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    private SubmitEstablishmentCommandHandler SubmitHandler() =>
        new(_fakes.Repository.Object, _fakes.Guard.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    [Fact]
    public async Task Given_ValidInput_When_Creating_Then_TheDraftIsSavedUnderItsOwnContextWithCreatedEventAndDefaultSettings()
    {
        Establishment? added = null;
        _fakes.Repository.Setup(r => r.AddAsync(It.IsAny<Establishment>(), It.IsAny<CancellationToken>()))
            .Callback<Establishment, CancellationToken>((e, _) => added = e).Returns(Task.CompletedTask);

        var result = await CreateHandler().HandleAsync(new CreateEstablishmentCommand("Clinique", "clinic", null, null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _fakes.ContextsUsed.ShouldBe([added!.Id]);
        _fakes.Repository.Verify(r => r.AddSettingsAsync(It.Is<EstablishmentSettings>(s => s.EstablishmentId == added.Id && s.Version == 1), It.IsAny<CancellationToken>()), Times.Once);
        var created = _fakes.Enqueued.ShouldHaveSingleItem();
        created.RoutingKey.ShouldBe("directory.establishment-created");
        created.Event.ShouldBeOfType<EstablishmentCreatedIntegrationEvent>().CreatedByKeycloakUserId.ShouldBe("kc-admin-1");
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_UnknownKind_When_Creating_Then_NothingIsSaved()
    {
        var result = await CreateHandler().HandleAsync(new CreateEstablishmentCommand("Clinique", "spa", null, null), CancellationToken.None);

        result.Error.Code.ShouldBe("directory.invalid_kind");
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AnotherActiveEstablishment_When_Updating_Then_TheResourceIsNotFoundAndNothingIsLoaded()
    {
        _fakes.Guard.Setup(g => g.IsActiveEstablishment(It.IsAny<Guid>())).Returns(Result.Failure(AccessGuardErrors.OutOfScope));
        var handler = new UpdateEstablishmentCommandHandler(_fakes.Repository.Object, _fakes.Guard.Object, _fakes.UnitOfWork.Object, _fakes.Projector.Object);

        var result = await handler.HandleAsync(new UpdateEstablishmentCommand(Guid.NewGuid(), "X", "clinic", null, null), CancellationToken.None);

        result.Error.ShouldBe(AccessGuardErrors.OutOfScope);
        _fakes.Repository.Verify(r => r.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_DraftWithoutSite_When_Submitting_Then_MissingSiteAndNoEvent()
    {
        var draft = Fakes.Draft();
        _fakes.Repository.Setup(r => r.GetAsync(draft.Id, It.IsAny<CancellationToken>())).ReturnsAsync(draft);
        _fakes.Repository.Setup(r => r.GetSitesAsync(draft.Id, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _fakes.Repository.Setup(r => r.GetDocumentsAsync(draft.Id, It.IsAny<CancellationToken>())).ReturnsAsync([EstablishmentDocument.Create(Guid.NewGuid(), draft.Id, EstablishmentDocument.AuthorisationKind)]);

        var result = await SubmitHandler().HandleAsync(new SubmitEstablishmentCommand(draft.Id), CancellationToken.None);

        result.Error.Code.ShouldBe("directory.missing_site");
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_CompleteSiteAndAuthorisation_When_Submitting_Then_SubmittedEventIsEnqueued()
    {
        var draft = Fakes.Draft();
        var site = Site.Create(draft.Id, "Site", "cocody", null, "Rue 12", null, null, null, "{\"monday\":[\"08:00-17:00\"]}").Value;
        _fakes.Repository.Setup(r => r.GetAsync(draft.Id, It.IsAny<CancellationToken>())).ReturnsAsync(draft);
        _fakes.Repository.Setup(r => r.GetSitesAsync(draft.Id, It.IsAny<CancellationToken>())).ReturnsAsync([site]);
        _fakes.Repository.Setup(r => r.GetDocumentsAsync(draft.Id, It.IsAny<CancellationToken>())).ReturnsAsync([EstablishmentDocument.Create(Guid.NewGuid(), draft.Id, EstablishmentDocument.AuthorisationKind)]);

        var result = await SubmitHandler().HandleAsync(new SubmitEstablishmentCommand(draft.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("pending_verification");
        var submitted = _fakes.Enqueued.ShouldHaveSingleItem();
        submitted.RoutingKey.ShouldBe("directory.establishment-submitted");
        submitted.Event.ShouldBeOfType<EstablishmentSubmittedIntegrationEvent>().EstablishmentId.ShouldBe(draft.Id);
    }

    [Fact]
    public async Task Given_PendingEstablishmentWithAVerifiedPractitioner_When_Verifying_Then_ItIsPublishedUnderTheTargetContextWithTwoEvents()
    {
        var pending = Fakes.Pending();
        _fakes.Repository.Setup(r => r.GetAsync(pending.Id, It.IsAny<CancellationToken>())).ReturnsAsync(pending);
        _fakes.Repository.Setup(r => r.CountVerifiedActivePractitionersAsync(pending.Id, It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await VerifyHandler().HandleAsync(new VerifyEstablishmentCommand(pending.Id), CancellationToken.None);

        result.Value.Status.ShouldBe("published");
        _fakes.ContextsUsed.ShouldBe([pending.Id]);
        _fakes.Enqueued.Select(e => e.RoutingKey).ShouldBe(["directory.establishment-verified", "directory.admin-action-recorded"]);
        _fakes.Enqueued[1].Event.ShouldBeOfType<DirectoryAdminActionRecordedIntegrationEvent>().Action.ShouldBe("verify");
    }

    [Fact]
    public async Task Given_SuspendedEstablishment_When_Verifying_Then_TheAuditActionIsLiftSuspension()
    {
        var suspended = Fakes.Verified();
        suspended.Suspend("Controle", null, Fakes.Now);
        _fakes.Repository.Setup(r => r.GetAsync(suspended.Id, It.IsAny<CancellationToken>())).ReturnsAsync(suspended);

        var result = await VerifyHandler().HandleAsync(new VerifyEstablishmentCommand(suspended.Id), CancellationToken.None);

        result.Value.Status.ShouldBe("verified");
        _fakes.Enqueued[1].Event.ShouldBeOfType<DirectoryAdminActionRecordedIntegrationEvent>().Action.ShouldBe("lift-suspension");
    }

    [Fact]
    public async Task Given_UnknownEstablishment_When_Verifying_Then_NotFound()
    {
        var result = await VerifyHandler().HandleAsync(new VerifyEstablishmentCommand(Guid.NewGuid()), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task Given_NoReason_When_Rejecting_Then_ReasonRequiredAndNothingSaved()
    {
        var pending = Fakes.Pending();
        _fakes.Repository.Setup(r => r.GetAsync(pending.Id, It.IsAny<CancellationToken>())).ReturnsAsync(pending);

        var result = await RejectHandler().HandleAsync(new RejectEstablishmentCommand(pending.Id, null), CancellationToken.None);

        result.Error.Code.ShouldBe("verification.reason_required");
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_Reason_When_Rejecting_Then_RejectedEventCarriesTheReason()
    {
        var pending = Fakes.Pending();
        _fakes.Repository.Setup(r => r.GetAsync(pending.Id, It.IsAny<CancellationToken>())).ReturnsAsync(pending);

        var result = await RejectHandler().HandleAsync(new RejectEstablishmentCommand(pending.Id, "Autorisation illisible"), CancellationToken.None);

        result.Value.Status.ShouldBe("rejected");
        _fakes.Enqueued[0].RoutingKey.ShouldBe("directory.establishment-rejected");
        var rejected = _fakes.Enqueued[0].Event.ShouldBeOfType<EstablishmentRejectedIntegrationEvent>();
        rejected.Reason.ShouldBe("Autorisation illisible");
        rejected.Name.ShouldBe(pending.Name);
        rejected.EstablishmentId.ShouldBe(pending.Id);
        rejected.RejectedAt.ShouldNotBe(default);
    }

    [Fact]
    public async Task Given_PublishedEstablishment_When_Suspending_Then_TheEventAsksToCancelAppointments()
    {
        var verified = Fakes.Verified();
        _fakes.Repository.Setup(r => r.GetAsync(verified.Id, It.IsAny<CancellationToken>())).ReturnsAsync(verified);

        var result = await SuspendHandler().HandleAsync(new SuspendEstablishmentCommand(verified.Id, "Controle sanitaire", null, CancelUpcomingAppointments: true), CancellationToken.None);

        result.Value.Status.ShouldBe("suspended");
        _fakes.Enqueued[0].RoutingKey.ShouldBe("directory.establishment-suspended");
        var suspended = _fakes.Enqueued[0].Event.ShouldBeOfType<EstablishmentSuspendedIntegrationEvent>();
        suspended.CancelUpcomingAppointments.ShouldBeTrue();
        suspended.Reason.ShouldBe("Controle sanitaire");
    }
}
