using Healthy.Notification.Application.Email;
using Healthy.Notification.Infrastructure.Email;
using Healthy.Notification.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Notification.IntegrationTests.Consumers;

/// <summary>
/// E-mails de la plateforme (itération 12, D8) sur le courtier et la base réels : un e-mail par événement et par destinataire, y compris quand l'événement est
/// livré deux fois (deux <c>MessageId</c>, même <c>EventId</c>). L'envoi passe par le simulateur (<c>Email:Provider</c> = <c>Simulator</c>).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class EmailConsumersTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private static Task<IReadOnlyList<EmailMessage>> SentAsync(NotificationScenario scenario) =>
        scenario.WithScopeAsync(sp => Task.FromResult(sp.GetRequiredService<SimulatorEmailSender>().Sent));

    [Fact]
    public async Task Given_RegisteredProfessionalThenVerified_When_EventDeliveredTwice_Then_SingleEmailToTheProjectedAddress()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        var professionalId = Guid.NewGuid();
        await scenario.PublishAsync("staff.professional-registered",
            new ProfessionalRegisteredIntegrationEvent { ProfessionalId = professionalId, Email = "awa@example.ci", FirstName = "Awa", LastName = "Kouassi" }, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.staff.professional-registered", 1, Timeout);

        var verified = new ProfessionalVerifiedIntegrationEvent { ProfessionalId = professionalId, Profession = "medecin", VerifiedBy = "kc-verifier" };
        await scenario.PublishAsync("staff.professional-verified", verified, Guid.NewGuid().ToString());
        await scenario.PublishAsync("staff.professional-verified", verified, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.staff.professional-verified", 2, Timeout);

        var sent = await SentAsync(scenario);
        sent.Count.ShouldBe(1);
        sent[0].To.ShouldBe("awa@example.ci");
    }

    [Fact]
    public async Task Given_MemberInvited_When_Consumed_Then_InvitationWithLinkIsSent()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        await scenario.PublishAsync("staff.member-invited",
            new MemberInvitedIntegrationEvent
            {
                MembershipId = Guid.NewGuid(),
                Email = "invite@example.ci",
                Roles = ["secretary"],
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                InvitationLink = "https://pro.test/invitations/jeton"
            }, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.staff.member-invited", 1, Timeout);

        var sent = await SentAsync(scenario);
        sent.ShouldHaveSingleItem().Body.ShouldContain("https://pro.test/invitations/jeton");
    }

    [Fact]
    public async Task Given_ActiveAdmin_When_EstablishmentVerified_Then_AdminReceivesAnEmailNamingTheEstablishment()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        var professionalId = Guid.NewGuid();
        var establishmentId = Guid.NewGuid();
        await scenario.PublishAsync("staff.professional-registered",
            new ProfessionalRegisteredIntegrationEvent { ProfessionalId = professionalId, Email = "admin@example.ci", FirstName = "Admin", LastName = "Un" }, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.staff.professional-registered", 1, Timeout);
        await scenario.PublishAsync("staff.membership-changed",
            new MembershipChangedIntegrationEvent
            {
                EstablishmentId = establishmentId,
                MembershipId = Guid.NewGuid(),
                ProfessionalId = professionalId,
                Roles = ["establishment_admin"],
                Status = "active"
            }, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.staff.membership-changed", 1, Timeout);

        await scenario.PublishAsync("directory.establishment-verified",
            new EstablishmentVerifiedIntegrationEvent { EstablishmentId = establishmentId, Name = "Clinique du Lac" }, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.directory.establishment-verified", 1, Timeout);

        var sent = await SentAsync(scenario);
        var mail = sent.ShouldHaveSingleItem();
        mail.To.ShouldBe("admin@example.ci");
        mail.Body.ShouldContain("Clinique du Lac");
    }

    [Fact]
    public async Task Given_TeamAddress_When_ProfessionalAndEstablishmentSubmitted_Then_TwoAlertsAreSent()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        await scenario.PublishAsync("staff.professional-submitted", new ProfessionalSubmittedIntegrationEvent { ProfessionalId = Guid.NewGuid() }, Guid.NewGuid().ToString());
        await scenario.PublishAsync("directory.establishment-submitted", new EstablishmentSubmittedIntegrationEvent { EstablishmentId = Guid.NewGuid() }, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.staff.professional-submitted", 1, Timeout);
        await scenario.WaitForAcknowledgementAsync("notification.directory.establishment-submitted", 1, Timeout);

        var sent = await SentAsync(scenario);
        sent.Count.ShouldBe(2);
        sent.ShouldAllBe(m => m.To == "verification@seneya.test");
    }

    [Fact]
    public async Task Given_RejectionBeforeRegistration_When_Consumed_Then_NoEmailIsSentWhileTheContactIsMissing()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        await scenario.PublishAsync("staff.professional-rejected",
            new ProfessionalRejectedIntegrationEvent { ProfessionalId = Guid.NewGuid(), Reason = "Motif" }, Guid.NewGuid().ToString());

        // Contact absent : l'échec est transitoire (reprise différée) ; aucun e-mail n'est envoyé tant que la projection manque.
        await Task.Delay(TimeSpan.FromSeconds(3));
        (await SentAsync(scenario)).ShouldBeEmpty();
    }
}
