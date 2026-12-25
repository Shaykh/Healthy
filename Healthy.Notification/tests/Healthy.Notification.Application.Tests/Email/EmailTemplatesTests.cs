using Healthy.Notification.Application.Email;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.Email;

public sealed class EmailTemplatesTests
{
    [Fact]
    public void Given_Invitation_When_Rendering_Then_ContainsLinkAndExpiryAndRolesInFrench()
    {
        var mail = EmailTemplates.MemberInvitation("https://pro.example/invitations/abc", new DateTime(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc), ["secretary"]);

        mail.Subject.ShouldContain("Invitation");
        mail.Body.ShouldContain("https://pro.example/invitations/abc");
        mail.Body.ShouldContain("16/12/2026");
        mail.Body.ShouldContain("secrétaire");
    }

    [Fact]
    public void Given_Invitation_When_Rendering_Then_DescribesTheNominalTotpEnrolmentFromAComputer()
    {
        var mail = EmailTemplates.MemberInvitation("https://pro.example/invitations/abc", new DateTime(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc), ["establishment_admin"]);

        mail.Body.ShouldContain("portail pro sur un ordinateur");
        mail.Body.ShouldContain("QR code");
        mail.Body.ShouldContain("téléphone");
        mail.Body.ShouldContain("application d'authentification");
        EmailTemplates.Version.ShouldBe("2");
    }

    [Fact]
    public void Given_Rejection_When_Rendering_Then_ContainsTheReason()
    {
        EmailTemplates.ProfessionalRejected("Awa", "Diplôme illisible").Body.ShouldContain("Diplôme illisible");
        EmailTemplates.EstablishmentRejected("Clinique du Lac", "Autorisation périmée").Body.ShouldContain("Autorisation périmée");
    }

    [Fact]
    public void Given_EstablishmentTemplates_When_Rendering_Then_NameAppears()
    {
        EmailTemplates.EstablishmentVerified("Clinique du Lac").Body.ShouldContain("Clinique du Lac");
        EmailTemplates.EstablishmentSuspended("Clinique du Lac", "Contrôle", null).Body.ShouldContain("Clinique du Lac");
    }

    [Fact]
    public void Given_Templates_When_Rendering_Then_NoHealthDataNorInternalIdentifiers()
    {
        var all = new[]
        {
            EmailTemplates.ProfessionalVerified("Awa"), EmailTemplates.ProfessionalSuspended("Awa", "Motif", DateTime.UtcNow),
            EmailTemplates.VerificationAlertProfessional(), EmailTemplates.VerificationAlertEstablishment()
        };
        all.ShouldAllBe(m => !m.Body.Contains("@") && !m.Subject.Contains("@"));
    }

    [Fact]
    public void Given_Templates_When_Reading_Then_VersionIsDeclared() => EmailTemplates.Version.ShouldNotBeNullOrWhiteSpace();
}
