using System.Text.Json;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>
/// Catégorie <c>Seed</c> (itération 17, D19) : crée le volet paiement du jeu de recette puis le contrôle par la Gateway. Les trois paiements sont relus et un second
/// passage ne doit en créer aucun (idempotence). Demande le paiement en ligne activé.
/// </summary>
[Collection(E2ECollection.Name)]
[Trait("Category", "Seed")]
public sealed class PaymentSeedTests
{
    private readonly GatewayE2EFixture _fixture;

    public PaymentSeedTests(GatewayE2EFixture fixture) => _fixture = fixture;

    [SeedFact]
    public async Task Given_TheSeededPayments_When_RunningThemAgain_Then_TheSamePaidRefundedAndPendingPaymentsAreKept()
    {
        var seeder = new RecetteSeeder(_fixture);
        await seeder.RunAsync();
        var booking = await seeder.RunBookingAsync();
        var first = await seeder.RunPaymentAsync(booking);
        var second = await seeder.RunPaymentAsync(booking);

        second.ShouldBe(first);
        var payments = new OnlinePaymentClient(_fixture, new ProfessionalPublisher(_fixture));
        var mine = await payments.MyPaymentsAsync(booking.PatientToken);
        Status(mine, first.PaidPaymentId).ShouldBe("succeeded");
        Status(mine, first.RefundedPaymentId).ShouldBe("refunded");
        Status(mine, first.PendingPaymentId).ShouldBeOneOf("initiated", "pending");
    }

    private static string Status(IEnumerable<JsonElement> payments, Guid id) =>
        payments.Single(p => p.GetProperty("id").GetGuid() == id).GetProperty("status").GetString()!;
}
