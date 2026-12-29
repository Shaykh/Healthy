using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests;

/// <summary>
/// Itération 14 (Task 6) : les routes anonymes de l'annuaire et de la couverture CMU sont exposées sans jeton ; la limitation de débit par adresse IP
/// de la Gateway doit donc s'y appliquer comme aux autres routes (429 au-delà du plafond), avant tout appel au service.
/// </summary>
public class AnonymousRateLimitingTests
{
    [Theory]
    [InlineData("/api/v1/directory/search")]
    [InlineData("/api/v1/directory/professionals/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/v1/directory/establishments/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/v1/directory/referentials/specialties")]
    [InlineData("/api/v1/coverage/catalog")]
    [InlineData("/api/v1/slots?professionalId=00000000-0000-0000-0000-000000000001&actId=00000000-0000-0000-0000-000000000002")]
    [InlineData("/api/v1/booking-conditions?professionalId=00000000-0000-0000-0000-000000000001&siteId=00000000-0000-0000-0000-000000000003&actId=00000000-0000-0000-0000-000000000002")]
    public async Task Given_AnonymousRoute_When_CallsExceedTheLimit_Then_GatewayAnswers429(string path)
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "false");
            builder.UseSetting("RateLimiting:Default:PermitLimit", "3");
            builder.UseSetting("RateLimiting:Default:WindowSeconds", "60");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
        });
        using var client = factory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
            statuses.Add((await client.GetAsync(path)).StatusCode);

        // Les trois premiers appels passent la limitation (le backend est absent : 502 ou 503, jamais 401 ni 429) ; les suivants sont refusés.
        statuses.Take(3).ShouldAllBe(status => status != HttpStatusCode.TooManyRequests && status != HttpStatusCode.Unauthorized, path);
        statuses.Skip(3).ShouldAllBe(status => status == HttpStatusCode.TooManyRequests, path);
    }

    [Fact]
    public async Task Given_PaymentWebhookRoute_When_CallsExceedTheLimit_Then_GatewayAnswers429()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "false");
            builder.UseSetting("RateLimiting:Default:PermitLimit", "3");
            builder.UseSetting("RateLimiting:Default:WindowSeconds", "60");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
        });
        using var client = factory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
            statuses.Add((await client.PostAsync("/api/v1/payments/webhooks/simulator", new StringContent("{}"))).StatusCode);

        statuses.Take(3).ShouldAllBe(status => status != HttpStatusCode.TooManyRequests && status != HttpStatusCode.Unauthorized);
        statuses.Skip(3).ShouldAllBe(status => status == HttpStatusCode.TooManyRequests);
    }
}
