using System.Net;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// Scénarios de résilience qui pilotent Docker (compose « full ») : backend arrêté, backend lent. Ils exigent la CLI <c>docker</c>
/// et la pile lancée par le compose « full » ; l'état de la pile est toujours restauré dans un <c>finally</c>. Les tests E2E ne
/// s'exécutent pas en parallèle (voir <see cref="E2ECollection"/>), un backend arrêté ne perturbe donc pas les autres tests.
/// </summary>
[Collection(E2ECollection.Name)]
public sealed class GatewayResilienceE2ETests
{
    private const string BillingService = "billing-api";

    private readonly GatewayE2EFixture _fixture;

    public GatewayResilienceE2ETests(GatewayE2EFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Health_WhenBackendDown_Returns503_Then200()
    {
        try
        {
            await ComposeRunner.RunAsync("stop", BillingService);

            var down = await _fixture.GetAsync("/health", authenticated: false);
            down.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        }
        finally
        {
            await ComposeRunner.RunAsync("start", BillingService);
        }

        await WaitForHealthyAsync();
        var up = await _fixture.GetAsync("/health", authenticated: false);
        up.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    // Backend lent simulé par « docker compose pause » (D29) : le noyau accepte la connexion mais le processus ne répond plus ;
    // la Gateway répond 504 à l'expiration de l'ActivityTimeout du cluster (30 s). Aucun code de test dans les API.
    [Fact]
    public async Task Gateway_Timeout_WhenBackendSlow_Returns504()
    {
        try
        {
            await ComposeRunner.RunAsync("pause", BillingService);

            var response = await _fixture.GetAsync("/api/invoices");

            response.StatusCode.ShouldBe(HttpStatusCode.GatewayTimeout);
        }
        finally
        {
            await ComposeRunner.RunAsync("unpause", BillingService);
        }

        await WaitForHealthyAsync();
    }

    /// <summary>Attend que la santé agrégée de la Gateway repasse à 200 (au plus 90 s).</summary>
    private async Task WaitForHealthyAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(90);
        HttpStatusCode? last = null;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var response = await _fixture.GetAsync("/health", authenticated: false);
                last = response.StatusCode;
                if (last == HttpStatusCode.OK)
                    return;
            }
            catch (HttpRequestException)
            {
                // Gateway momentanément injoignable : on réessaie jusqu'à l'échéance.
            }

            await Task.Delay(1000);
        }

        last.ShouldBe(HttpStatusCode.OK, "The stack should be healthy again after the backend is restored");
    }
}
