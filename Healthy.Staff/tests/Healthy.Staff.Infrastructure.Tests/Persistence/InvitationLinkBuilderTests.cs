using Healthy.Staff.Infrastructure.Invitations;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace Healthy.Staff.Infrastructure.Tests.Persistence;

/// <summary>Lien d'invitation : adresse du portail professionnel configurable, jeton encodé.</summary>
public sealed class InvitationLinkBuilderTests
{
    private static InvitationLinkBuilder Builder(string? baseUrl)
    {
        var values = baseUrl is null ? [] : new Dictionary<string, string?> { ["Invitations:BaseUrl"] = baseUrl };
        return new InvitationLinkBuilder(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
    }

    [Fact]
    public void Given_ConfiguredBaseUrl_When_Building_Then_TheTokenIsAppended()
    {
        Builder("https://pro.seneya.example/invitation/").Build("abc.def").ShouldBe("https://pro.seneya.example/invitation/abc.def");
    }

    [Fact]
    public void Given_NoConfiguration_When_Building_Then_TheDevelopmentUrlIsUsed()
    {
        Builder(null).Build("abc").ShouldBe($"{InvitationLinkBuilder.DefaultBaseUrl}/abc");
    }
}
