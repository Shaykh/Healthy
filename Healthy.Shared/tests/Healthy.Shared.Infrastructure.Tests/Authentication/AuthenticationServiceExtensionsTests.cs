using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Authentication;

public class AuthenticationServiceExtensionsTests
{
    private static IAuthorizationPolicyProvider BuildProvider(string? authority)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Authentication:Authority"] = authority })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddKeycloakJwtAuthentication(configuration);

        return services.BuildServiceProvider().GetRequiredService<IAuthorizationPolicyProvider>();
    }

    public static IEnumerable<object?[]> Authorities() =>
    [
        [null],
        [""],
        ["https://keycloak.test/realms/healthy"]
    ];

    [Theory]
    [MemberData(nameof(Authorities))]
    public async Task Given_AnyAuthorityConfiguration_When_ResolvingPolicies_Then_AllPoliciesAreRegistered(string? authority)
    {
        var provider = BuildProvider(authority);

        foreach (var name in new[]
                 {
                     Policies.RequireAdmin, Policies.RequireDoctorOrNurse, Policies.RequireBillingStaff,
                     Policies.RequireReceptionistOrAbove, Policies.RequireMedicalRecords
                 })
        {
            (await provider.GetPolicyAsync(name)).ShouldNotBeNull(name);
        }
    }
}
