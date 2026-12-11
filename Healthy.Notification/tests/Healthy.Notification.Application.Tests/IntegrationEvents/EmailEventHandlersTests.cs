using Healthy.Notification.Application.Email;
using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.IntegrationEvents;

public sealed class EmailEventHandlersTests
{
    private static readonly Guid ProfessionalId = Guid.NewGuid();
    private static readonly Guid EstablishmentId = Guid.NewGuid();
    private const string TeamAddress = "verification@seneya.test";

    private readonly Mock<IEmailProjectionRepository> _projections = new();
    private readonly Mock<IEmailDispatcher> _dispatcher = new();
    private readonly Mock<IEstablishmentContextAccessor> _context = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IVerificationTeamAddress> _team = new();

    public EmailEventHandlersTests()
    {
        _context.Setup(c => c.Use(It.IsAny<Guid?>(), It.IsAny<Guid?>())).Returns(Mock.Of<IDisposable>());
        _team.Setup(t => t.Address).Returns(TeamAddress);
    }

    private void GivenContact(string email = "awa@example.ci") =>
        _projections.Setup(p => p.GetContactAsync(ProfessionalId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProfessionalContact.Create(ProfessionalId, email, "Awa", "Kouassi", DateTime.UtcNow.AddDays(-1)));

    [Fact]
    public async Task Given_ProfessionalRegistered_When_Handling_Then_ContactIsProjectedWithoutEmail()
    {
        ProfessionalContact? added = null;
        _projections.Setup(p => p.AddContactAsync(It.IsAny<ProfessionalContact>(), It.IsAny<CancellationToken>()))
            .Callback<ProfessionalContact, CancellationToken>((c, _) => added = c).Returns(Task.CompletedTask);
        var handler = new ProfessionalRegisteredIntegrationEventHandler(_projections.Object, _unitOfWork.Object, NullLogger<ProfessionalRegisteredIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new ProfessionalRegisteredIntegrationEvent { ProfessionalId = ProfessionalId, Email = "awa@example.ci", FirstName = "Awa", LastName = "Kouassi" });

        added.ShouldNotBeNull();
        added.Id.ShouldBe(ProfessionalId);
        added.Email.ShouldBe("awa@example.ci");
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _dispatcher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_ContactAlreadyProjected_When_ReplayingAnOlderEvent_Then_StateIsUnchanged()
    {
        var existing = ProfessionalContact.Create(ProfessionalId, "new@example.ci", "Awa", "Kouassi", DateTime.UtcNow);
        _projections.Setup(p => p.GetContactAsync(ProfessionalId, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var handler = new ProfessionalRegisteredIntegrationEventHandler(_projections.Object, _unitOfWork.Object, NullLogger<ProfessionalRegisteredIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new ProfessionalRegisteredIntegrationEvent
        {
            ProfessionalId = ProfessionalId,
            Email = "old@example.ci",
            FirstName = "A",
            LastName = "B",
            OccurredOn = DateTime.UtcNow.AddDays(-3)
        });

        existing.Email.ShouldBe("new@example.ci");
        _projections.Verify(p => p.AddContactAsync(It.IsAny<ProfessionalContact>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_MemberInvited_When_Handling_Then_InvitationIsSentToTheInvitedAddress()
    {
        var membershipId = Guid.NewGuid();
        var handler = new MemberInvitedIntegrationEventHandler(_dispatcher.Object);
        var integrationEvent = new MemberInvitedIntegrationEvent
        {
            MembershipId = membershipId,
            Email = "invite@example.ci",
            Roles = ["secretary"],
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            InvitationLink = "https://pro.example/invitations/tok"
        };

        await handler.HandleAsync(integrationEvent);

        _dispatcher.Verify(d => d.SendOnceAsync(
            integrationEvent.EventId, EmailTemplateCodes.MemberInvitation, membershipId.ToString(), "invite@example.ci",
            It.Is<RenderedEmail>(m => m.Body.Contains("https://pro.example/invitations/tok")), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_ProfessionalVerified_When_Handling_Then_ContactReceivesTheEmail()
    {
        GivenContact();
        var handler = new ProfessionalVerifiedIntegrationEventHandler(_projections.Object, _dispatcher.Object);
        var integrationEvent = new ProfessionalVerifiedIntegrationEvent { ProfessionalId = ProfessionalId, Profession = "medecin", VerifiedBy = "kc-1" };

        await handler.HandleAsync(integrationEvent);

        _dispatcher.Verify(d => d.SendOnceAsync(
            integrationEvent.EventId, EmailTemplateCodes.ProfessionalVerified, ProfessionalId.ToString(), "awa@example.ci", It.IsAny<RenderedEmail>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_NoContactYet_When_ProfessionalVerified_Then_ThrowsSoThatTheMessageIsRetried()
    {
        var handler = new ProfessionalVerifiedIntegrationEventHandler(_projections.Object, _dispatcher.Object);

        await Should.ThrowAsync<InvalidOperationException>(() => handler.HandleAsync(new ProfessionalVerifiedIntegrationEvent { ProfessionalId = ProfessionalId }));
        _dispatcher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_ProfessionalRejected_When_Handling_Then_EmailCarriesTheReason()
    {
        GivenContact();
        var handler = new ProfessionalRejectedIntegrationEventHandler(_projections.Object, _dispatcher.Object);

        await handler.HandleAsync(new ProfessionalRejectedIntegrationEvent { ProfessionalId = ProfessionalId, Reason = "Diplôme illisible" });

        _dispatcher.Verify(d => d.SendOnceAsync(
            It.IsAny<Guid>(), EmailTemplateCodes.ProfessionalRejected, ProfessionalId.ToString(), "awa@example.ci",
            It.Is<RenderedEmail>(m => m.Body.Contains("Diplôme illisible")), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_ProfessionalSuspended_When_Handling_Then_EmailCarriesTheReason()
    {
        GivenContact();
        var handler = new ProfessionalSuspendedIntegrationEventHandler(_projections.Object, _dispatcher.Object);

        await handler.HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = ProfessionalId, Reason = "Plainte en cours" });

        _dispatcher.Verify(d => d.SendOnceAsync(
            It.IsAny<Guid>(), EmailTemplateCodes.ProfessionalSuspended, ProfessionalId.ToString(), "awa@example.ci",
            It.Is<RenderedEmail>(m => m.Body.Contains("Plainte en cours")), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_MembershipChanged_When_Handling_Then_AdminIsProjectedUnderTheEventEstablishment()
    {
        EstablishmentAdmin? added = null;
        _projections.Setup(p => p.AddAdminAsync(It.IsAny<EstablishmentAdmin>(), It.IsAny<CancellationToken>()))
            .Callback<EstablishmentAdmin, CancellationToken>((a, _) => added = a).Returns(Task.CompletedTask);
        var handler = new MembershipChangedIntegrationEventHandler(_context.Object, _projections.Object, _unitOfWork.Object, NullLogger<MembershipChangedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new MembershipChangedIntegrationEvent
        {
            EstablishmentId = EstablishmentId,
            MembershipId = Guid.NewGuid(),
            ProfessionalId = ProfessionalId,
            Roles = ["establishment_admin"],
            Status = "active"
        });

        _context.Verify(c => c.Use(EstablishmentId, null), Times.Once);
        added.ShouldNotBeNull();
        added.IsActiveAdmin.ShouldBeTrue();
        added.EstablishmentId.ShouldBe(EstablishmentId);
    }

    [Fact]
    public async Task Given_MembershipChangedWithoutEstablishment_When_Handling_Then_ThePermanentFailureGoesToTheDlq()
    {
        var handler = new MembershipChangedIntegrationEventHandler(_context.Object, _projections.Object, _unitOfWork.Object, NullLogger<MembershipChangedIntegrationEventHandler>.Instance);

        await Should.ThrowAsync<PermanentIntegrationEventException>(() => handler.HandleAsync(new MembershipChangedIntegrationEvent { MembershipId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task Given_RevokedAdmin_When_MembershipChanges_Then_AdminIsNoLongerActive()
    {
        var existing = EstablishmentAdmin.Create(Guid.NewGuid(), EstablishmentId, ProfessionalId, ["establishment_admin"], "active", DateTime.UtcNow.AddHours(-1));
        _projections.Setup(p => p.GetAdminAsync(existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var handler = new MembershipChangedIntegrationEventHandler(_context.Object, _projections.Object, _unitOfWork.Object, NullLogger<MembershipChangedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new MembershipChangedIntegrationEvent
        {
            EstablishmentId = EstablishmentId,
            MembershipId = existing.Id,
            ProfessionalId = ProfessionalId,
            Roles = ["establishment_admin"],
            Status = "revoked"
        });

        existing.IsActiveAdmin.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_TwoAdminsOneWithoutContact_When_EstablishmentVerified_Then_OneEmailIsSentAndTheOtherIsSkipped()
    {
        var second = Guid.NewGuid();
        GivenContact();
        _projections.Setup(p => p.GetActiveAdminProfessionalIdsAsync(EstablishmentId, It.IsAny<CancellationToken>())).ReturnsAsync([ProfessionalId, second]);
        var handler = new EstablishmentVerifiedIntegrationEventHandler(_context.Object, _projections.Object, _dispatcher.Object, NullLogger<EstablishmentVerifiedIntegrationEventHandler>.Instance);
        var integrationEvent = new EstablishmentVerifiedIntegrationEvent { EstablishmentId = EstablishmentId, Name = "Clinique du Lac" };

        await handler.HandleAsync(integrationEvent);

        _context.Verify(c => c.Use(EstablishmentId, null), Times.Once);
        _dispatcher.Verify(d => d.SendOnceAsync(
            integrationEvent.EventId, EmailTemplateCodes.EstablishmentVerified, ProfessionalId.ToString(), "awa@example.ci",
            It.Is<RenderedEmail>(m => m.Body.Contains("Clinique du Lac")), It.IsAny<CancellationToken>()), Times.Once);
        _dispatcher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_Admins_When_EstablishmentRejected_Then_EmailCarriesNameAndReason()
    {
        GivenContact();
        _projections.Setup(p => p.GetActiveAdminProfessionalIdsAsync(EstablishmentId, It.IsAny<CancellationToken>())).ReturnsAsync([ProfessionalId]);
        var handler = new EstablishmentRejectedIntegrationEventHandler(_context.Object, _projections.Object, _dispatcher.Object, NullLogger<EstablishmentRejectedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new EstablishmentRejectedIntegrationEvent { EstablishmentId = EstablishmentId, Name = "Clinique du Lac", Reason = "Autorisation périmée" });

        _dispatcher.Verify(d => d.SendOnceAsync(
            It.IsAny<Guid>(), EmailTemplateCodes.EstablishmentRejected, ProfessionalId.ToString(), "awa@example.ci",
            It.Is<RenderedEmail>(m => m.Body.Contains("Autorisation périmée") && m.Body.Contains("Clinique du Lac")), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_Admins_When_EstablishmentSuspended_Then_EmailIsSent()
    {
        GivenContact();
        _projections.Setup(p => p.GetActiveAdminProfessionalIdsAsync(EstablishmentId, It.IsAny<CancellationToken>())).ReturnsAsync([ProfessionalId]);
        var handler = new EstablishmentSuspendedIntegrationEventHandler(_context.Object, _projections.Object, _dispatcher.Object, NullLogger<EstablishmentSuspendedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new EstablishmentSuspendedIntegrationEvent { EstablishmentId = EstablishmentId, Name = "Clinique du Lac", Reason = "Contrôle" });

        _dispatcher.Verify(d => d.SendOnceAsync(
            It.IsAny<Guid>(), EmailTemplateCodes.EstablishmentSuspended, ProfessionalId.ToString(), "awa@example.ci", It.IsAny<RenderedEmail>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_TeamAddressConfigured_When_ProfessionalSubmitted_Then_AlertIsSentToTheTeam()
    {
        var handler = new ProfessionalSubmittedIntegrationEventHandler(_team.Object, _dispatcher.Object);
        var integrationEvent = new ProfessionalSubmittedIntegrationEvent { ProfessionalId = ProfessionalId };

        await handler.HandleAsync(integrationEvent);

        _dispatcher.Verify(d => d.SendOnceAsync(
            integrationEvent.EventId, EmailTemplateCodes.VerificationAlertProfessional, EmailTemplateCodes.VerificationTeamRecipient, TeamAddress,
            It.IsAny<RenderedEmail>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_TeamAddressConfigured_When_EstablishmentSubmitted_Then_AlertIsSentToTheTeam()
    {
        var handler = new EstablishmentSubmittedIntegrationEventHandler(_team.Object, _dispatcher.Object);
        var integrationEvent = new EstablishmentSubmittedIntegrationEvent { EstablishmentId = EstablishmentId };

        await handler.HandleAsync(integrationEvent);

        _dispatcher.Verify(d => d.SendOnceAsync(
            integrationEvent.EventId, EmailTemplateCodes.VerificationAlertEstablishment, EmailTemplateCodes.VerificationTeamRecipient, TeamAddress,
            It.IsAny<RenderedEmail>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_NoTeamAddress_When_SubmissionEvents_Then_NothingIsSent()
    {
        _team.Setup(t => t.Address).Returns((string?)null);

        await new ProfessionalSubmittedIntegrationEventHandler(_team.Object, _dispatcher.Object).HandleAsync(new ProfessionalSubmittedIntegrationEvent());
        await new EstablishmentSubmittedIntegrationEventHandler(_team.Object, _dispatcher.Object).HandleAsync(new EstablishmentSubmittedIntegrationEvent());

        _dispatcher.VerifyNoOtherCalls();
    }
}
