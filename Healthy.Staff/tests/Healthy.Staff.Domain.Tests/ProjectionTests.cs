using Shouldly;

namespace Healthy.Staff.Domain.Tests;

/// <summary>Projections locales de Staff : référentiels (D15) et justificatifs de professionnels (RG-010).</summary>
public sealed class ProjectionTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Given_ReferentialEntry_When_OlderEventApplied_Then_ItIsIgnored()
    {
        var entry = ReferentialProjection.Create("professions", "medecin", true, true, Now);

        entry.Apply(false, false, Now.AddMinutes(-1)).ShouldBeFalse();
        entry.Active.ShouldBeTrue();
        entry.Apply(false, true, Now.AddMinutes(1)).ShouldBeTrue();
        entry.Active.ShouldBeFalse();
    }

    [Fact]
    public void Given_Document_When_Created_Then_KindAndSubjectAreKept()
    {
        var professionalId = Guid.NewGuid();
        var document = ProfessionalDocument.Create(Guid.NewGuid(), professionalId, DocumentKinds.Diploma);

        document.ProfessionalId.ShouldBe(professionalId);
        document.Kind.ShouldBe("diploma");
    }

    [Fact]
    public void Given_Membership_When_LinkBuilt_Then_OnlyIdentifiersRolesAndStatusAreCopied()
    {
        var membership = Membership.CreateActive(Guid.NewGuid(), Guid.NewGuid(), "a@b.ci", ["establishment_admin"], true, Now);

        var link = MembershipLink.From(membership);

        link.Id.ShouldBe(membership.Id);
        link.ProfessionalId.ShouldBe(membership.ProfessionalId);
        link.LinkedEstablishmentId.ShouldBe(membership.EstablishmentId);
        link.Roles.ShouldBe(membership.Roles);
        link.Status.ShouldBe(MembershipStatus.Active);
        link.PendingPractitionerGrant.ShouldBeTrue();

        membership.GrantPractitionerIfPending();
        link.Apply(membership);
        link.PendingPractitionerGrant.ShouldBeFalse();
        link.Roles.ShouldBe(["establishment_admin", "practitioner"]);
    }
}
