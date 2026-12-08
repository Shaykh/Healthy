using System.Security.Claims;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Authentication;

/// <summary>D16 : identité de développement étendue (<c>PatientId</c>, <c>ProfessionalId</c>, <c>Establishments</c> au format JSON du claim ou à l'ancien format).</summary>
public sealed class DevelopmentIdentityTests
{
    private static readonly Guid EstablishmentA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid EstablishmentB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static async Task<ClaimsPrincipal> AuthenticateAsync(Dictionary<string, string?> settings)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(Environments.Development);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddKeycloakJwtAuthentication(configuration, environment.Object);
        await using var provider = services.BuildServiceProvider();

        var context = new DefaultHttpContext { RequestServices = provider };
        var result = await provider.GetRequiredService<IAuthenticationService>().AuthenticateAsync(context, scheme: null);
        result.Succeeded.ShouldBeTrue();
        return result.Principal!;
    }

    [Fact]
    public async Task Given_PatientAndProfessionalIds_When_Authenticating_Then_ClaimsAreIssued()
    {
        var patientId = Guid.NewGuid();
        var professionalId = Guid.NewGuid();

        var user = await AuthenticateAsync(new()
        {
            ["Authentication:Development:PatientId"] = patientId.ToString(),
            ["Authentication:Development:ProfessionalId"] = professionalId.ToString()
        });

        user.FindFirst("patient_id")!.Value.ShouldBe(patientId.ToString());
        user.FindFirst("professional_id")!.Value.ShouldBe(professionalId.ToString());
    }

    [Fact]
    public async Task Given_NoIdentifiers_When_Authenticating_Then_NoSpecificClaim()
    {
        var user = await AuthenticateAsync([]);

        user.FindFirst("patient_id").ShouldBeNull();
        user.FindFirst("professional_id").ShouldBeNull();
        user.FindFirst("establishments").ShouldBeNull();
    }

    [Fact]
    public async Task Given_EstablishmentsAsJsonWithRoles_When_Authenticating_Then_RolesAreKept()
    {
        var json = $$"""[{"id":"{{EstablishmentA}}","roles":["secretary"]},{"id":"{{EstablishmentB}}","roles":["practitioner","reception"]}]""";

        var user = await AuthenticateAsync(new() { ["Authentication:Development:Establishments"] = json });

        EstablishmentClaims.IsMember(user, EstablishmentA).ShouldBeTrue();
        EstablishmentClaims.GetRoles(user, EstablishmentA).ShouldBe(["secretary"]);
        EstablishmentClaims.GetRoles(user, EstablishmentB).ShouldBe(["practitioner", "reception"], ignoreOrder: true);
    }

    [Fact]
    public async Task Given_EstablishmentsInLegacyFormat_When_Authenticating_Then_MembershipsWithoutRoles()
    {
        var user = await AuthenticateAsync(new() { ["Authentication:Development:Establishments"] = $" {EstablishmentA} , {EstablishmentB},, " });

        EstablishmentClaims.IsMember(user, EstablishmentA).ShouldBeTrue();
        EstablishmentClaims.IsMember(user, EstablishmentB).ShouldBeTrue();
        EstablishmentClaims.GetRoles(user, EstablishmentA).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("[{\"id\":\"not-a-uuid\",\"roles\":[]}]")]
    [InlineData("[{\"roles\":[\"secretary\"]}]")]
    [InlineData("[{\"id\":\"11111111-1111-1111-1111-111111111111\",\"roles\":")]
    [InlineData("11111111-1111-1111-1111-111111111111,nope")]
    public async Task Given_InvalidEstablishments_When_Authenticating_Then_StartupFails(string configured)
    {
        await Should.ThrowAsync<InvalidOperationException>(
            () => AuthenticateAsync(new() { ["Authentication:Development:Establishments"] = configured }));
    }

    [Fact]
    public async Task Given_InvalidPatientId_When_Authenticating_Then_StartupFails()
    {
        await Should.ThrowAsync<InvalidOperationException>(
            () => AuthenticateAsync(new() { ["Authentication:Development:PatientId"] = "nope" }));
    }
}
