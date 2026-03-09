using System.Net;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// E2E tests against the running stack. Require infrastructure (docker compose) and Gateway + at least one API (e.g. Billing) to be running.
/// See Healthy.E2E/README.md for how to start the stack.
/// </summary>
public sealed class GatewayE2ETests : IClassFixture<GatewayE2EFixture>
{
    private readonly GatewayE2EFixture _fixture;

    public GatewayE2ETests(GatewayE2EFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Gateway_Health_Returns200Or503()
    {
        var response = await _fixture.HttpClient.GetAsync("/health");

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.ServiceUnavailable);
        if (response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType is { } mt)
            mt.ShouldContain("json");
    }

    [Fact]
    public async Task Gateway_ProxiesToBillingInvoices_Returns200Or401()
    {
        var response = await _fixture.HttpClient.GetAsync("/api/invoices");

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Unauthorized);
        if (response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType is { } mt)
            mt.ShouldContain("json");
    }

    [Theory]
    [InlineData("/api/patients")]
    [InlineData("/api/staff")]
    [InlineData("/api/appointments")]
    [InlineData("/api/items")]
    [InlineData("/api/medicalrecords")]
    [InlineData("/api/notifications")]
    public async Task Gateway_ProxiesToApi_Returns200Or401(string path)
    {
        var response = await _fixture.HttpClient.GetAsync(path);

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Unauthorized);
        if (response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType is { } mt)
            mt.ShouldContain("json");
    }
}
