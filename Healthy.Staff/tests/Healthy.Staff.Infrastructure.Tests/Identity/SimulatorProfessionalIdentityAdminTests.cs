using Healthy.Staff.Application.Abstractions;
using Healthy.Staff.Infrastructure.Identity;
using Shouldly;

namespace Healthy.Staff.Infrastructure.Tests.Identity;

/// <summary>Simulateur mémoire de l'administration de l'identité (D7) : mêmes opérations idempotentes que l'adaptateur Keycloak.</summary>
public sealed class SimulatorProfessionalIdentityAdminTests
{
    [Fact]
    public async Task Given_Simulator_When_Setting_Then_StateIsReadableAndOverwritten()
    {
        var simulator = new SimulatorProfessionalIdentityAdmin();
        var id = Guid.NewGuid();
        var professional = Guid.NewGuid();

        await simulator.SetProfessionalIdAsync("kc-1", professional);
        await simulator.SetEstablishmentsAsync("kc-1", [new IdentityEstablishment(id, ["secretary"])]);
        await simulator.SetEstablishmentsAsync("kc-1", [new IdentityEstablishment(id, ["establishment_admin"])]);
        await simulator.SetMfaRequiredAsync("kc-1", true);

        var user = simulator.Get("kc-1")!;
        user.ProfessionalId.ShouldBe(professional);
        user.Establishments.ShouldHaveSingleItem().Roles.ShouldBe(["establishment_admin"]);
        user.MfaRequired.ShouldBeTrue();
        await simulator.SetMfaRequiredAsync("kc-1", false);
        simulator.Get("kc-1")!.MfaRequired.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_Simulator_When_MfaBecomesRequired_Then_SessionsAreClosedOnThatTransitionOnly()
    {
        var simulator = new SimulatorProfessionalIdentityAdmin();

        await simulator.SetMfaRequiredAsync("kc-1", false);
        await simulator.SetMfaRequiredAsync("kc-1", true);
        await simulator.SetMfaRequiredAsync("kc-1", true);
        simulator.Get("kc-1")!.SessionLogouts.ShouldBe(1);

        await simulator.SetMfaRequiredAsync("kc-1", false);
        await simulator.SetMfaRequiredAsync("kc-1", true);
        simulator.Get("kc-1")!.SessionLogouts.ShouldBe(2);
    }

    [Fact]
    public void Given_UnknownUser_When_Reading_Then_Null() => new SimulatorProfessionalIdentityAdmin().Get("nobody").ShouldBeNull();
}
