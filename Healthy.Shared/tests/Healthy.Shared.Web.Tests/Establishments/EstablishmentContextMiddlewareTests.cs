using System.Security.Claims;
using System.Text.Json;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Web.Establishments;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace Healthy.Shared.Web.Tests.Establishments;

public sealed class EstablishmentContextMiddlewareTests
{
    private static readonly Guid EstablishmentA = Guid.NewGuid();
    private static readonly Guid EstablishmentB = Guid.NewGuid();

    private readonly EstablishmentContext _context = new();

    [Fact]
    public async Task Given_NoHeader_When_Invoked_Then_NoEstablishmentIsActiveAndNextIsCalled()
    {
        var http = CreateHttpContext(authenticated: true, header: null);
        Guid? seen = Guid.NewGuid();

        await Invoke(http, () => seen = _context.EstablishmentId);

        seen.ShouldBeNull();
        http.Response.StatusCode.ShouldBe(200);
    }

    [Fact]
    public async Task Given_HeaderOnAnonymousRequest_When_Invoked_Then_HeaderIsIgnoredAndNextIsCalled()
    {
        var http = CreateHttpContext(authenticated: false, header: EstablishmentA.ToString());
        Guid? seen = Guid.NewGuid();
        var nextCalled = false;

        await Invoke(http, () =>
        {
            nextCalled = true;
            seen = _context.EstablishmentId;
        });

        nextCalled.ShouldBeTrue();
        seen.ShouldBeNull();
        http.Response.StatusCode.ShouldBe(200);
    }

    [Theory]
    [InlineData("not-a-uuid")]
    [InlineData("")]
    [InlineData("12345")]
    public async Task Given_InvalidHeader_When_Invoked_Then_400InvalidIdAndNextNotCalled(string value)
    {
        var http = CreateHttpContext(authenticated: true, header: value, establishmentsClaim: EstablishmentA);
        var nextCalled = false;

        await Invoke(http, () => nextCalled = true);

        nextCalled.ShouldBeFalse();
        var problem = await ReadProblemAsync(http, 400);
        problem.GetProperty("code").GetString().ShouldBe("establishment.invalid_id");
        problem.GetProperty("category").GetString().ShouldBe("Validation");
        problem.GetProperty("type").GetString().ShouldBe("https://healthy.ci/problems/establishment.invalid_id");
        problem.GetProperty("correlationId").GetString().ShouldBe("corr-1");
    }

    [Fact]
    public async Task Given_SeveralHeaderValues_When_Invoked_Then_400InvalidId()
    {
        var http = CreateHttpContext(authenticated: true, header: null, establishmentsClaim: EstablishmentA);
        http.Request.Headers[EstablishmentClaims.HeaderName] = new[] { EstablishmentA.ToString(), EstablishmentB.ToString() };

        await Invoke(http, () => { });

        (await ReadProblemAsync(http, 400)).GetProperty("code").GetString().ShouldBe("establishment.invalid_id");
    }

    [Fact]
    public async Task Given_EstablishmentNotInClaim_When_Invoked_Then_403NotMemberAndNextNotCalled()
    {
        var http = CreateHttpContext(authenticated: true, header: EstablishmentB.ToString(), establishmentsClaim: EstablishmentA);
        var nextCalled = false;

        await Invoke(http, () => nextCalled = true);

        nextCalled.ShouldBeFalse();
        var problem = await ReadProblemAsync(http, 403);
        problem.GetProperty("code").GetString().ShouldBe("establishment.not_member");
        problem.GetProperty("category").GetString().ShouldBe("Forbidden");
        problem.GetProperty("status").GetInt32().ShouldBe(403);
    }

    [Fact]
    public async Task Given_NoClaim_When_Invoked_Then_403NotMember()
    {
        var http = CreateHttpContext(authenticated: true, header: EstablishmentA.ToString());

        await Invoke(http, () => { });

        (await ReadProblemAsync(http, 403)).GetProperty("code").GetString().ShouldBe("establishment.not_member");
    }

    [Fact]
    public async Task Given_MemberEstablishment_When_Invoked_Then_ContextIsActiveDuringNextAndRestoredAfter()
    {
        var http = CreateHttpContext(authenticated: true, header: EstablishmentA.ToString(), establishmentsClaim: EstablishmentA);
        Guid? seen = null;

        await Invoke(http, () => seen = _context.EstablishmentId);

        seen.ShouldBe(EstablishmentA);
        _context.EstablishmentId.ShouldBeNull();
        http.Response.StatusCode.ShouldBe(200);
    }

    [Fact]
    public async Task Given_PatientClaim_When_Invoked_Then_PatientScopeIsActive()
    {
        var patient = Guid.NewGuid();
        var http = CreateHttpContext(authenticated: true, header: null, patientClaim: patient);
        Guid? seenPatient = null;
        Guid? seenEstablishment = Guid.NewGuid();

        await Invoke(http, () =>
        {
            seenPatient = _context.PatientId;
            seenEstablishment = _context.EstablishmentId;
        });

        seenPatient.ShouldBe(patient);
        seenEstablishment.ShouldBeNull();
    }

    [Fact]
    public async Task Given_NextThrows_When_Invoked_Then_ContextIsStillRestored()
    {
        var http = CreateHttpContext(authenticated: true, header: EstablishmentA.ToString(), establishmentsClaim: EstablishmentA);

        await Should.ThrowAsync<InvalidOperationException>(() => Invoke(http, () => throw new InvalidOperationException("boom")));

        _context.EstablishmentId.ShouldBeNull();
    }

    private Task Invoke(HttpContext http, Action next)
    {
        var middleware = new EstablishmentContextMiddleware(_ =>
        {
            next();
            return Task.CompletedTask;
        });
        return middleware.InvokeAsync(http, _context);
    }

    private static DefaultHttpContext CreateHttpContext(bool authenticated, string? header, Guid? establishmentsClaim = null, Guid? patientClaim = null)
    {
        var claims = new List<Claim>();
        if (establishmentsClaim is not null)
            claims.Add(new Claim(EstablishmentClaims.ClaimType, EstablishmentClaims.Serialize([establishmentsClaim.Value])));
        if (patientClaim is not null)
            claims.Add(new Claim(EstablishmentClaims.PatientClaimType, patientClaim.Value.ToString()));

        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(authenticated ? new ClaimsIdentity(claims, "test") : new ClaimsIdentity(claims))
        };
        http.Response.Body = new MemoryStream();
        http.Items[CorrelationIdConstants.ItemsKey] = "corr-1";
        if (header is not null)
            http.Request.Headers[EstablishmentClaims.HeaderName] = header;
        return http;
    }

    private static async Task<JsonElement> ReadProblemAsync(HttpContext http, int expectedStatus)
    {
        http.Response.StatusCode.ShouldBe(expectedStatus);
        http.Response.ContentType.ShouldBe("application/problem+json");
        http.Response.Body.Position = 0;
        using var reader = new StreamReader(http.Response.Body, leaveOpen: true);
        return JsonSerializer.Deserialize<JsonElement>(await reader.ReadToEndAsync());
    }
}
