using System.Net;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>
/// Catégorie <c>Seed</c> (itération 16, D18) : crée le volet réservation du jeu de recette puis le contrôle par la Gateway. Les comptes exacts (trois
/// rendez-vous futurs, un passé, une inscription, une personne à charge) prouvent aussi l'idempotence au second passage.
/// </summary>
[Collection(E2ECollection.Name)]
[Trait("Category", "Seed")]
public sealed class BookingSeedTests
{
    private readonly GatewayE2EFixture _fixture;

    public BookingSeedTests(GatewayE2EFixture fixture) => _fixture = fixture;

    [SeedFact]
    public async Task Given_TheSeededBookings_When_ReadingThemThroughTheGateway_Then_TheD18CasesArePresentWithoutDuplicates()
    {
        var seeder = new RecetteSeeder(_fixture);
        await seeder.RunAsync();
        var seed = await seeder.RunBookingAsync();
        var publisher = new ProfessionalPublisher(_fixture);

        (await RecetteSeeder.ListAppointmentsAsync(publisher, seed.PatientToken, "upcoming", seed.PatientId, seed.ReferenceProfessionalId))
            .Count.ShouldBe(BookingDataSet.FutureAppointments);
        (await RecetteSeeder.ListAppointmentsAsync(publisher, seed.PatientToken, "past", seed.PatientId, seed.PastProfessionalId)).Count.ShouldBe(1);

        var dependents = await ReadOkAsync(await publisher.SendAsync(seed.PatientToken, HttpMethod.Get, "/api/v1/patients/me/dependents"));
        dependents.EnumerateArray().Count(d => d.GetProperty("firstName").GetString() == BookingDataSet.Dependent.FirstName).ShouldBe(1);
        // P2 n'est pas responsable de la personne à charge de P1 (CT-16-007).
        var others = await ReadOkAsync(await publisher.SendAsync(seed.WaitlistToken, HttpMethod.Get, "/api/v1/patients/me/dependents"));
        others.EnumerateArray().Select(d => d.GetProperty("id").GetGuid()).ShouldNotContain(seed.DependentId);

        var waitlist = await ReadOkAsync(await publisher.SendAsync(seed.WaitlistToken, HttpMethod.Get, "/api/v1/waitlist/mine"));
        waitlist.EnumerateArray().Count(e => e.GetProperty("professionalId").GetGuid() == seed.ReferenceProfessionalId).ShouldBe(1);

        // Établissement sans paiement sur place : depuis l'itération 17 (D6), avec le paiement en ligne activé (défaut de la pile), il est réservable en ligne seulement.
        await SeedWait.UntilAsync(
            $"booking conditions of professional {seed.NoPaymentProfessionalId} offer the online payment only",
            async () =>
            {
                var response = await publisher.GetAnonymousAsync(
                    $"/api/v1/booking-conditions?professionalId={seed.NoPaymentProfessionalId}&siteId={seed.NoPaymentSiteId}&actId={seed.NoPaymentActId}");
                return (response.StatusCode, Body: await response.Content.ReadAsStringAsync());
            },
            state => state.StatusCode == HttpStatusCode.OK
                && JsonSerializer.Deserialize<JsonElement>(state.Body).GetProperty("paymentModes").EnumerateArray().Select(m => m.GetString()).SequenceEqual(["online"]),
            state => $"{(int)state.StatusCode} {state.Body}");

        // Fiche non publiée (D8) : aucun créneau, conditions refusées.
        await SeedWait.UntilAsync(
            $"booking conditions of professional {seed.UnpublishedProfessionalId} refused with appointment.not_bookable",
            async () =>
            {
                var response = await publisher.GetAnonymousAsync(
                    $"/api/v1/booking-conditions?professionalId={seed.UnpublishedProfessionalId}&siteId={seed.UnpublishedSiteId}&actId={seed.UnpublishedActId}");
                return (response.StatusCode, Body: await response.Content.ReadAsStringAsync());
            },
            state => state.StatusCode == HttpStatusCode.Conflict && state.Body.Contains("appointment.not_bookable", StringComparison.Ordinal),
            state => $"{(int)state.StatusCode} {state.Body}");
        (await publisher.SlotsAsync(seed.UnpublishedProfessionalId, seed.UnpublishedActId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(14))).ShouldBeEmpty();

        (await publisher.GetAnonymousAsync($"/api/v1/directory/professionals/{seed.UnpublishedProfessionalId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<JsonElement> ReadOkAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ProfessionalPublisher.ReadAsync(response);
    }
}
