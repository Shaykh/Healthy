using System.Security.Claims;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.Establishments;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Establishments;

public sealed class EstablishmentClaimsTests
{
    private static readonly Guid EstablishmentA = Guid.NewGuid();
    private static readonly Guid EstablishmentB = Guid.NewGuid();

    private static ClaimsPrincipal User(params Claim[] claims) => new(new ClaimsIdentity(claims, "test"));

    [Fact]
    public void Given_ClaimWithJsonArray_When_CheckingMembership_Then_ListedEstablishmentsAreMembers()
    {
        var user = User(new Claim("establishments", $"[{{\"id\":\"{EstablishmentA}\",\"roles\":[\"practitioner\"]}},{{\"id\":\"{EstablishmentB}\",\"roles\":[]}}]"));

        EstablishmentClaims.IsMember(user, EstablishmentA).ShouldBeTrue();
        EstablishmentClaims.IsMember(user, EstablishmentB).ShouldBeTrue();
        EstablishmentClaims.IsMember(user, Guid.NewGuid()).ShouldBeFalse();
    }

    [Fact]
    public void Given_OneClaimPerObject_When_CheckingMembership_Then_EstablishmentsAreMembers()
    {
        var user = User(
            new Claim("establishments", $"{{\"id\":\"{EstablishmentA}\",\"roles\":[]}}"),
            new Claim("establishments", $"{{\"id\":\"{EstablishmentB}\",\"roles\":[]}}"));

        EstablishmentClaims.IsMember(user, EstablishmentA).ShouldBeTrue();
        EstablishmentClaims.IsMember(user, EstablishmentB).ShouldBeTrue();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("42")]
    [InlineData("[{\"id\":\"not-a-uuid\"}]")]
    [InlineData("[{\"roles\":[]}]")]
    [InlineData("[\"x\"]")]
    public void Given_MalformedClaim_When_CheckingMembership_Then_NoMembership(string value)
    {
        EstablishmentClaims.IsMember(User(new Claim("establishments", value)), EstablishmentA).ShouldBeFalse();
    }

    [Fact]
    public void Given_NoClaim_When_CheckingMembership_Then_NoMembership()
    {
        EstablishmentClaims.IsMember(User(), EstablishmentA).ShouldBeFalse();
    }

    [Fact]
    public void Given_PatientIdClaim_When_Reading_Then_ReturnsGuidOrNull()
    {
        var patient = Guid.NewGuid();

        EstablishmentClaims.GetPatientId(User(new Claim("patient_id", patient.ToString()))).ShouldBe(patient);
        EstablishmentClaims.GetPatientId(User(new Claim("patient_id", "nope"))).ShouldBeNull();
        EstablishmentClaims.GetPatientId(User()).ShouldBeNull();
    }

    [Fact]
    public void Given_Establishments_When_Serializing_Then_FormatIsTheDocumentedClaimFormat()
    {
        var json = EstablishmentClaims.Serialize([EstablishmentA]);

        json.ShouldBe($"[{{\"id\":\"{EstablishmentA}\",\"roles\":[]}}]");
        EstablishmentClaims.IsMember(User(new Claim("establishments", json)), EstablishmentA).ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ,  ")]
    public void Given_EmptyConfiguration_When_ParsingEstablishments_Then_EmptyList(string? configured)
    {
        DevelopmentAuthenticationHandler.ParseEstablishments(configured).ShouldBeEmpty();
    }

    [Fact]
    public void Given_CommaSeparatedUuids_When_ParsingEstablishments_Then_ReturnsThem()
    {
        var result = DevelopmentAuthenticationHandler.ParseEstablishments($" {EstablishmentA} , {EstablishmentB},");

        result.Select(m => m.Id).ShouldBe([EstablishmentA, EstablishmentB]);
        result.ShouldAllBe(m => m.Roles.Count == 0);
    }

    [Fact]
    public void Given_InvalidUuid_When_ParsingEstablishments_Then_Throws()
    {
        Should.Throw<InvalidOperationException>(() => DevelopmentAuthenticationHandler.ParseEstablishments($"{EstablishmentA},oops"))
            .Message.ShouldContain("oops");
    }
}
