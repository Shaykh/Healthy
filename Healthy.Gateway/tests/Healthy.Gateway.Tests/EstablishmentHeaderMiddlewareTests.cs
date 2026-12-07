using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Healthy.Gateway.Middleware;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests;

/// <summary>CT-09-006 : les quatre cas de D10 (en-tête absent, anonyme, non UUID, non membre) et les réponses problem+json au format C11.</summary>
public sealed class EstablishmentHeaderMiddlewareTests
{
    private static readonly Guid EstablishmentA = Guid.NewGuid();
    private static readonly Guid EstablishmentB = Guid.NewGuid();

    [Fact]
    public async Task Given_NoHeader_When_Invoked_Then_PassesThroughUntouched()
    {
        var context = CreateContext(authenticated: true, header: null, member: EstablishmentA);

        var nextCalled = await Invoke(context);

        nextCalled.ShouldBeTrue();
        context.Request.Headers.ContainsKey(EstablishmentClaims.HeaderName).ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(200);
    }

    [Fact]
    public async Task Given_HeaderOnAnonymousRequest_When_Invoked_Then_HeaderIsRemovedAndRequestContinues()
    {
        var context = CreateContext(authenticated: false, header: EstablishmentA.ToString(), member: null);
        var headerSeenByNext = "unset";

        var nextCalled = await Invoke(context, c => headerSeenByNext = c.Request.Headers[EstablishmentClaims.HeaderName].ToString());

        nextCalled.ShouldBeTrue();
        headerSeenByNext.ShouldBeEmpty();
        context.Request.Headers.ContainsKey(EstablishmentClaims.HeaderName).ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(200);
    }

    [Theory]
    [InlineData("not-a-uuid")]
    [InlineData("")]
    [InlineData("123")]
    public async Task Given_AuthenticatedRequestWithNonUuidHeader_When_Invoked_Then_400InvalidId(string value)
    {
        var context = CreateContext(authenticated: true, header: value, member: EstablishmentA);

        var nextCalled = await Invoke(context);

        nextCalled.ShouldBeFalse();
        var problem = await ReadProblemAsync(context, 400);
        problem.GetProperty("code").GetString().ShouldBe("establishment.invalid_id");
        problem.GetProperty("category").GetString().ShouldBe("Validation");
        problem.GetProperty("type").GetString().ShouldBe("https://healthy.ci/problems/establishment.invalid_id");
        problem.GetProperty("status").GetInt32().ShouldBe(400);
        problem.GetProperty("correlationId").GetString().ShouldBe("corr-1");
    }

    [Fact]
    public async Task Given_AuthenticatedRequestWithRepeatedHeader_When_Invoked_Then_400InvalidId()
    {
        var context = CreateContext(authenticated: true, header: null, member: EstablishmentA);
        context.Request.Headers[EstablishmentClaims.HeaderName] = new[] { EstablishmentA.ToString(), EstablishmentA.ToString() };

        var nextCalled = await Invoke(context);

        nextCalled.ShouldBeFalse();
        (await ReadProblemAsync(context, 400)).GetProperty("code").GetString().ShouldBe("establishment.invalid_id");
    }

    [Fact]
    public async Task Given_AuthenticatedRequestForAnotherEstablishment_When_Invoked_Then_403NotMember()
    {
        var context = CreateContext(authenticated: true, header: EstablishmentB.ToString(), member: EstablishmentA);

        var nextCalled = await Invoke(context);

        nextCalled.ShouldBeFalse();
        var problem = await ReadProblemAsync(context, 403);
        problem.GetProperty("code").GetString().ShouldBe("establishment.not_member");
        problem.GetProperty("category").GetString().ShouldBe("Forbidden");
        problem.GetProperty("type").GetString().ShouldBe("https://healthy.ci/problems/establishment.not_member");
        problem.GetProperty("correlationId").GetString().ShouldBe("corr-1");
    }

    [Fact]
    public async Task Given_AuthenticatedRequestWithoutEstablishmentsClaim_When_Invoked_Then_403NotMember()
    {
        var context = CreateContext(authenticated: true, header: EstablishmentA.ToString(), member: null);

        var nextCalled = await Invoke(context);

        nextCalled.ShouldBeFalse();
        (await ReadProblemAsync(context, 403)).GetProperty("code").GetString().ShouldBe("establishment.not_member");
    }

    [Fact]
    public async Task Given_AuthenticatedMember_When_Invoked_Then_HeaderIsForwardedUnchanged()
    {
        var context = CreateContext(authenticated: true, header: EstablishmentA.ToString(), member: EstablishmentA);
        var headerSeenByNext = string.Empty;

        var nextCalled = await Invoke(context, c => headerSeenByNext = c.Request.Headers[EstablishmentClaims.HeaderName].ToString());

        nextCalled.ShouldBeTrue();
        headerSeenByNext.ShouldBe(EstablishmentA.ToString());
        context.Response.StatusCode.ShouldBe(200);
    }

    // Câblage dans Program : schéma de développement (toujours authentifié) avec Authentication:Development:Establishments.

    [Fact]
    public async Task Given_GatewayInDevelopment_When_CallingWithInvalidHeader_Then_400ProblemJsonFromThePipeline()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/Patients");
        request.Headers.Add(EstablishmentClaims.HeaderName, "nope");

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("code").GetString().ShouldBe("establishment.invalid_id");
    }

    [Fact]
    public async Task Given_GatewayInDevelopment_When_CallingWithEstablishmentOutsideTheConfiguredList_Then_403ProblemJson()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/Patients");
        request.Headers.Add(EstablishmentClaims.HeaderName, EstablishmentB.ToString());

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("code").GetString().ShouldBe("establishment.not_member");
    }

    [Fact]
    public async Task Given_GatewayInDevelopment_When_CallingWithAMemberEstablishment_Then_RequestReachesTheProxy()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/Patients");
        request.Headers.Add(EstablishmentClaims.HeaderName, EstablishmentA.ToString());

        var response = await client.SendAsync(request);

        // Aucun service en aval en test : le proxy échoue (502/503/504 ou 500), mais la requête n'est ni refusée (400) ni interdite (403) par D10.
        response.StatusCode.ShouldNotBe(HttpStatusCode.BadRequest);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
            builder.UseSetting("Authentication:Development:Establishments", EstablishmentA.ToString());
        });

    private static async Task<bool> Invoke(HttpContext context, Action<HttpContext>? onNext = null)
    {
        var nextCalled = false;
        var middleware = new EstablishmentHeaderMiddleware(c =>
        {
            nextCalled = true;
            onNext?.Invoke(c);
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);
        return nextCalled;
    }

    private static DefaultHttpContext CreateContext(bool authenticated, string? header, Guid? member)
    {
        var claims = new List<Claim>();
        if (member is not null)
            claims.Add(new Claim(EstablishmentClaims.ClaimType, EstablishmentClaims.Serialize([member.Value])));

        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(authenticated ? new ClaimsIdentity(claims, "test") : new ClaimsIdentity(claims))
        };
        context.Response.Body = new MemoryStream();
        context.Items[CorrelationIdConstants.ItemsKey] = "corr-1";
        if (header is not null)
            context.Request.Headers[EstablishmentClaims.HeaderName] = header;
        return context;
    }

    private static async Task<JsonElement> ReadProblemAsync(HttpContext context, int expectedStatus)
    {
        context.Response.StatusCode.ShouldBe(expectedStatus);
        context.Response.ContentType.ShouldBe("application/problem+json");
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body, leaveOpen: true);
        return JsonSerializer.Deserialize<JsonElement>(await reader.ReadToEndAsync());
    }
}
