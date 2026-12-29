using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using Yarp.ReverseProxy.Configuration;

namespace Healthy.Gateway.Tests;

/// <summary>
/// Itération 12 (Task 10, D17) : routes et clusters de la plateforme (professionnels, établissements, vérification, justificatifs) et taille maximale
/// des requêtes de dépôt alignée sur Compliance.
/// </summary>
public class PlatformRoutingTests
{
    /// <summary>Limite de corps du dépôt de justificatif dans Compliance (<c>DocumentsController.RequestLimitBytes</c>) : 12 Mio, soit 10 Mo de fichier plus la marge multipart.</summary>
    private const long ComplianceRequestLimitBytes = 12L * 1024 * 1024;

    private static IProxyConfig LoadConfig()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
        });
        return factory.Services.GetRequiredService<IProxyConfigProvider>().GetConfig();
    }

    [Theory]
    [InlineData("/api/v1/patients/{**catch-all}", "patient-api")]
    [InlineData("/api/v1/consents/{**catch-all}", "compliance-api")]
    [InlineData("/api/v1/support/accounts/{**catch-all}", "patient-api")]
    [InlineData("/api/v1/establishments/{**catch-all}", "directory-api")]
    [InlineData("/api/v1/directory/{**catch-all}", "directory-api")]
    [InlineData("/api/v1/verifications/establishments/{**catch-all}", "directory-api")]
    [InlineData("/api/v1/professionals/{**catch-all}", "staff-api")]
    [InlineData("/api/v1/verifications/professionals/{**catch-all}", "staff-api")]
    [InlineData("/api/v1/memberships/{**catch-all}", "staff-api")]
    [InlineData("/api/v1/invitations/{**catch-all}", "staff-api")]
    [InlineData("/api/v1/acts/{**catch-all}", "staff-api")]
    [InlineData("/api/v1/support/{**catch-all}", "staff-api")]
    [InlineData("/api/v1/support/establishments/{**catch-all}", "directory-api")]
    [InlineData("/api/v1/admin/professionals/{**catch-all}", "staff-api")]
    [InlineData("/api/v1/admin/establishments/{**catch-all}", "directory-api")]
    [InlineData("/api/v1/admin/coverage/{**catch-all}", "compliance-api")]
    [InlineData("/api/v1/documents/{**catch-all}", "compliance-api")]
    [InlineData("/api/v1/slots/block/{**catch-all}", "appointment-api")]
    [InlineData("/api/v1/agenda", "appointment-api")]
    [InlineData("/api/v1/agenda/resources", "appointment-api")]
    [InlineData("/api/v1/availability-rules/{**catch-all}", "appointment-api")]
    [InlineData("/api/v1/payments/{**catch-all}", "payment-api")]
    [InlineData("/api/v1/payments/webhooks/{provider}", "payment-api")]
    [InlineData("/api/v1/admin/payments/{**catch-all}", "payment-api")]
    public void Given_PlatformPath_When_ReadingProxyConfiguration_Then_RouteTargetsTheOwningService(string path, string clusterId)
    {
        var config = LoadConfig();

        config.Routes.ShouldContain(route => route.Match.Path == path && route.ClusterId == clusterId);
    }

    [Fact]
    public void Given_CoverageCatalogRoutes_When_ReadingProxyConfiguration_Then_ReadIsAnonymousAndAdminImportIsProtected()
    {
        var config = LoadConfig();

        var publicRoute = config.Routes.Single(route => route.RouteId == "coverage-catalog-public-v1");
        publicRoute.ClusterId.ShouldBe("compliance-api");
        publicRoute.AuthorizationPolicy.ShouldBe("anonymous");
        publicRoute.Match.Path.ShouldBe("/api/v1/coverage/catalog");
        publicRoute.Match.Methods.ShouldBe(new[] { "GET" });

        var adminRoute = config.Routes.Single(route => route.Match.Path == "/api/v1/admin/coverage/{**catch-all}");
        adminRoute.AuthorizationPolicy.ShouldBeNull();
    }

    [Fact]
    public void Given_PaymentWebhookRoute_When_ReadingProxyConfiguration_Then_ItIsAnonymousPostOnlyWithABodyLimit()
    {
        var config = LoadConfig();

        var webhook = config.Routes.Single(route => route.RouteId == "payments-webhook-v1");
        webhook.AuthorizationPolicy.ShouldBe("anonymous");
        webhook.Match.Methods.ShouldBe(new[] { "POST" });
        webhook.MaxRequestBodySize.ShouldBe(16 * 1024);
        config.Routes.Single(route => route.RouteId == "payments-v1").AuthorizationPolicy.ShouldBeNull();
        config.Routes.Single(route => route.RouteId == "admin-payments-v1").AuthorizationPolicy.ShouldBeNull();
    }

    [Fact]
    public void Given_ProxyConfiguration_When_Loaded_Then_EveryRouteTargetsAnExistingCluster()
    {
        var config = LoadConfig();

        var clusters = config.Clusters.Select(cluster => cluster.ClusterId).ToHashSet();
        clusters.ShouldContain("directory-api");
        clusters.ShouldContain("compliance-api");
        config.Routes.ShouldAllBe(route => clusters.Contains(route.ClusterId!));
    }

    [Fact]
    public void Given_ConsentRequirementsRoute_When_ReadingProxyConfiguration_Then_ItIsAnonymousAndOtherConsentRoutesAreNot()
    {
        var config = LoadConfig();

        var requirements = config.Routes.Single(route => route.Match.Path == "/api/v1/consents/requirements");
        requirements.ClusterId.ShouldBe("compliance-api");
        requirements.AuthorizationPolicy.ShouldBe("anonymous");
        config.Routes.Single(route => route.Match.Path == "/api/v1/consents/{**catch-all}").AuthorizationPolicy.ShouldBeNull();
    }

    [Fact]
    public void Given_DocumentsRoute_When_ReadingProxyConfiguration_Then_MaxRequestBodySizeMatchesCompliance()
    {
        var config = LoadConfig();

        var documents = config.Routes.Single(route => route.Match.Path == "/api/v1/documents/{**catch-all}");
        documents.MaxRequestBodySize.ShouldBe(ComplianceRequestLimitBytes);
    }

    [Fact]
    public void Given_AgendaRoutes_When_ReadingProxyConfiguration_Then_OnlyTheSlotListIsAnonymousAndGetOnly()
    {
        var config = LoadConfig();

        var slots = config.Routes.Single(route => route.RouteId == "slots-v1");
        slots.ClusterId.ShouldBe("appointment-api");
        slots.AuthorizationPolicy.ShouldBe("anonymous");
        slots.Match.Path.ShouldBe("/api/v1/slots");
        slots.Match.Methods.ShouldBe(new[] { "GET" });

        foreach (var routeId in new[] { "slots-block-v1", "agenda-v1", "agenda-resources-v1", "availability-rules-v1" })
        {
            var route = config.Routes.Single(candidate => candidate.RouteId == routeId);
            route.ClusterId.ShouldBe("appointment-api");
            route.AuthorizationPolicy.ShouldBeNull(routeId);
        }
    }

    [Fact]
    public void Given_BookingRoutes_When_ReadingProxyConfiguration_Then_OnlyBookingConditionsIsAnonymousAndGetOnly()
    {
        var config = LoadConfig();

        var conditions = config.Routes.Single(route => route.RouteId == "booking-conditions-v1");
        conditions.ClusterId.ShouldBe("appointment-api");
        conditions.AuthorizationPolicy.ShouldBe("anonymous");
        conditions.Match.Path.ShouldBe("/api/v1/booking-conditions");
        conditions.Match.Methods.ShouldBe(new[] { "GET" });

        var appointments = config.Routes.Single(route => route.RouteId == "appointments-v1");
        appointments.ClusterId.ShouldBe("appointment-api");
        appointments.AuthorizationPolicy.ShouldBeNull();

        var waitlist = config.Routes.Single(route => route.RouteId == "waitlist-v1");
        waitlist.ClusterId.ShouldBe("appointment-api");
        waitlist.AuthorizationPolicy.ShouldBeNull();
        waitlist.Match.Path.ShouldBe("/api/v1/waitlist/{**catch-all}");
    }

    [Fact]
    public void Given_NotificationRoutes_When_ReadingProxyConfiguration_Then_OnlyThePlatformRoutesAreExposedAndProtected()
    {
        var config = LoadConfig();

        foreach (var (routeId, path) in new[]
        {
            ("notifications-v1", "/api/v1/notifications/{**catch-all}"),
            ("notification-preferences-v1", "/api/v1/notification-preferences/{**catch-all}")
        })
        {
            var route = config.Routes.Single(candidate => candidate.RouteId == routeId);
            route.ClusterId.ShouldBe("notification-api");
            route.AuthorizationPolicy.ShouldBeNull(routeId);
            route.Match.Path.ShouldBe(path);
        }

        config.Routes.ShouldNotContain(candidate => candidate.RouteId == "notifications");
    }
}
