using System.Security.Claims;
using System.Text.Json;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.Authentication;
using Microsoft.AspNetCore.Http;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Authentication;

/// <summary>D7 : <c>ICurrentUser</c> expose <c>sub</c>, <c>patient_id</c>, <c>professional_id</c>, les rôles du realm, les rôles de plateforme et les rôles de l'établissement actif.</summary>
public sealed class CurrentUserTests
{
    private static readonly Guid EstablishmentA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid EstablishmentB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static CurrentUser Build(IEnumerable<Claim>? claims, Guid? activeEstablishment = null, bool authenticated = true)
    {
        var identity = authenticated
            ? new ClaimsIdentity(claims ?? [], authenticationType: "test", nameType: ClaimTypes.Name, roleType: ClaimTypes.Role)
            : new ClaimsIdentity();
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.SetupGet(a => a.HttpContext).Returns(new DefaultHttpContext { User = new ClaimsPrincipal(identity) });
        var context = new Mock<IEstablishmentContext>();
        context.SetupGet(c => c.EstablishmentId).Returns(activeEstablishment);
        return new CurrentUser(accessor.Object, context.Object);
    }

    private static Claim Establishments(params (Guid Id, string[] Roles)[] memberships) =>
        new("establishments", JsonSerializer.Serialize(memberships.Select(m => new { id = m.Id, roles = m.Roles })), "JSON");

    [Fact]
    public void Given_TokenClaims_When_Reading_Then_IdentityIsExposed()
    {
        var patientId = Guid.NewGuid();
        var professionalId = Guid.NewGuid();
        var user = Build(
        [
            new Claim("sub", "user-1"),
            new Claim("patient_id", patientId.ToString()),
            new Claim("professional_id", professionalId.ToString()),
            new Claim(ClaimTypes.Role, "patient"),
            new Claim(ClaimTypes.Role, "professional")
        ]);

        user.IsAuthenticated.ShouldBeTrue();
        user.Subject.ShouldBe("user-1");
        user.PatientId.ShouldBe(patientId);
        user.ProfessionalId.ShouldBe(professionalId);
        user.RealmRoles.ShouldBe(["patient", "professional"], ignoreOrder: true);
    }

    [Fact]
    public void Given_MappedSubjectClaim_When_Reading_Then_SubjectIsFound() =>
        Build([new Claim(ClaimTypes.NameIdentifier, "mapped-1")]).Subject.ShouldBe("mapped-1");

    [Fact]
    public void Given_InvalidOrMissingIdentifiers_When_Reading_Then_Null()
    {
        var user = Build([new Claim("patient_id", "not-a-uuid")]);

        user.PatientId.ShouldBeNull();
        user.ProfessionalId.ShouldBeNull();
        user.Subject.ShouldBeNull();
    }

    [Fact]
    public void Given_PlatformRolesClaimWithOtherRealmRoles_When_Reading_Then_OnlyKnownPlatformRolesAreRetained()
    {
        // D5 : un autre rôle du realm présent dans platform_roles n'est pas retenu.
        var user = Build(
            new[] { "professional", "platform_admin", "mfa_required", "doctor", "verifier", "support", "moderator", "offline_access" }
                .Select(role => new Claim("platform_roles", role)));

        user.PlatformRoles.ShouldBe(["platform_admin", "verifier", "support", "moderator"], ignoreOrder: true);
    }

    [Fact]
    public void Given_ActiveEstablishment_When_Reading_Then_OnlyItsRolesAreExposed()
    {
        var claims = new[]
        {
            Establishments((EstablishmentA, ["practitioner"]), (EstablishmentB, ["secretary", "reception"]))
        };

        Build(claims, EstablishmentB).ActiveEstablishmentRoles.ShouldBe(["secretary", "reception"], ignoreOrder: true);
        Build(claims, EstablishmentA).ActiveEstablishmentRoles.ShouldBe(["practitioner"]);
    }

    [Fact]
    public void Given_NoActiveEstablishmentOrNotMember_When_Reading_Then_NoEstablishmentRole()
    {
        var claims = new[] { Establishments((EstablishmentA, ["practitioner"])) };

        Build(claims, activeEstablishment: null).ActiveEstablishmentRoles.ShouldBeEmpty();
        Build(claims, EstablishmentB).ActiveEstablishmentRoles.ShouldBeEmpty();
    }

    [Fact]
    public void Given_NoHttpContext_When_Reading_Then_AnonymousUser()
    {
        var accessor = new Mock<IHttpContextAccessor>();
        var user = new CurrentUser(accessor.Object, Mock.Of<IEstablishmentContext>());

        user.IsAuthenticated.ShouldBeFalse();
        user.Subject.ShouldBeNull();
        user.RealmRoles.ShouldBeEmpty();
        user.PlatformRoles.ShouldBeEmpty();
        user.ActiveEstablishmentRoles.ShouldBeEmpty();
    }

    [Fact]
    public void Given_AnonymousRequest_When_Reading_Then_NotAuthenticated() =>
        Build(null, authenticated: false).IsAuthenticated.ShouldBeFalse();

    [Fact]
    public void Given_EmailClaim_When_Reading_Then_EmailIsExposed() =>
        Build([new Claim("email", "dr.kouassi@example.org")]).Email.ShouldBe("dr.kouassi@example.org");

    [Fact]
    public void Given_MappedEmailClaim_When_Reading_Then_EmailIsExposed() =>
        Build([new Claim(ClaimTypes.Email, "dr.kouassi@example.org")]).Email.ShouldBe("dr.kouassi@example.org");

    [Fact]
    public void Given_NoEmailClaim_When_Reading_Then_EmailIsNull() =>
        Build([new Claim("sub", "user-1")]).Email.ShouldBeNull();
}
