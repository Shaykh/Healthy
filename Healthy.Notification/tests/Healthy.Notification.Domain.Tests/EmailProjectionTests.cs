using Healthy.Notification.Domain.Entities;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Domain.Tests;

public sealed class EmailProjectionTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Given_NewerEvent_When_ApplyingContact_Then_StateIsReplaced()
    {
        var contact = ProfessionalContact.Create(Guid.NewGuid(), "a@b.ci", "Awa", "Kouassi", Now);

        contact.Apply("c@d.ci", "Awa", "Kouassi", Now.AddMinutes(1)).ShouldBeTrue();

        contact.Email.ShouldBe("c@d.ci");
    }

    [Fact]
    public void Given_OlderEvent_When_ApplyingContact_Then_StateIsKept()
    {
        var contact = ProfessionalContact.Create(Guid.NewGuid(), "a@b.ci", "Awa", "Kouassi", Now);

        contact.Apply("old@d.ci", "x", "y", Now.AddMinutes(-1)).ShouldBeFalse();

        contact.Email.ShouldBe("a@b.ci");
    }

    [Theory]
    [InlineData("active", "establishment_admin", true)]
    [InlineData("active", "secretary", false)]
    [InlineData("revoked", "establishment_admin", false)]
    [InlineData("invited", "establishment_admin", false)]
    [InlineData("expired", "establishment_admin", false)]
    public void Given_Membership_When_Projecting_Then_OnlyActiveAdminsAreFlagged(string status, string role, bool expected)
    {
        var admin = EstablishmentAdmin.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), [role], status, Now);

        admin.IsActiveAdmin.ShouldBe(expected);
    }

    [Fact]
    public void Given_MembershipWithoutProfessional_When_Projecting_Then_NotAnActiveAdmin()
    {
        EstablishmentAdmin.Create(Guid.NewGuid(), Guid.NewGuid(), null, ["establishment_admin"], "active", Now).IsActiveAdmin.ShouldBeFalse();
    }

    [Fact]
    public void Given_OlderEvent_When_ApplyingMembership_Then_StateIsKept()
    {
        var admin = EstablishmentAdmin.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ["establishment_admin"], "active", Now);

        admin.Apply(admin.ProfessionalId, ["establishment_admin"], "revoked", Now.AddMinutes(-5)).ShouldBeFalse();

        admin.IsActiveAdmin.ShouldBeTrue();
    }
}
