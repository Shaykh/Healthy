using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Appointment.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.Appointment.IntegrationTests.Api;

/// <summary>
/// Cycle de vie des endpoints Appointments sur PostgreSQL (itération 03, tâche 6, partie B ; décision D8).
/// La création d'un rendez-vous ne dépend d'aucun autre service (pas d'appel HTTP vers Patient ou Staff : les identifiants sont de simples <see cref="Guid"/>) ; aucun substitut n'est nécessaire.
/// Les rendez-vous des scénarios sont créés par <c>POST /api/appointments</c>, comme le ferait un client réel.
/// Non-régression D9 étendue (étape 7) : le filtre de chevauchement de <c>AppointmentRepository.HasOverlappingAppointmentAsync</c> (qui portait sur <c>a.Status.Value</c>, non traduisible par EF Core)
/// faisait échouer la création et le report en 500 ; <c>UpdateAppointmentNotesCommandHandler</c> n'enregistrait pas ses modifications.
/// L'API est démarrée sans courtier : les événements écrits dans l'outbox ne sont pas publiés (acceptable pour ces scénarios).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AppointmentsApiTests(PostgreSqlFixture postgres)
{
    private static readonly Guid PatientId = Guid.NewGuid();
    private static readonly Guid StaffId = Guid.NewGuid();

    private static DateTime StartIn(int days) => DateTime.UtcNow.Date.AddDays(days).AddHours(9);

    /// <summary>Crée un rendez-vous par l'API (201 attendu) et renvoie son identifiant.</summary>
    private static async Task<Guid> CreateViaApiAsync(HttpClient client, DateTime start)
    {
        var created = await client.PostAsJsonAsync("/api/appointments", new { patientId = PatientId, staffId = StaffId, staffCode = "DOC", startTime = start, endTime = start.AddMinutes(30), notes = "Premier rendez-vous" });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<string> StatusOfAsync(HttpClient client, Guid id)
        => (await client.GetFromJsonAsync<JsonElement>($"/api/appointments/{id}")).GetProperty("status").GetString()!;

    /// <summary>CT-03-002 : lectures (id, patient, personnel, plage de dates), confirmation puis clôture, sur un rendez-vous créé par l'API.</summary>
    [Fact]
    public async Task Given_CreatedAppointment_When_RunningLifecycle_Then_EachEndpointReturnsExpectedStatus()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, Roles.Receptionist);
        var client = host.Client;
        var start = StartIn(10);
        var id = await CreateViaApiAsync(host.Client, start);

        var read = await client.GetAsync($"/api/appointments/{id}");
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await read.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("patientId").GetGuid().ShouldBe(PatientId);
        body.GetProperty("status").GetString().ShouldBe("Scheduled");
        body.GetProperty("code").GetString()!.ShouldContain("DOC");

        (await client.GetFromJsonAsync<JsonElement>($"/api/appointments/patient/{PatientId}")).EnumerateArray()
            .Select(a => a.GetProperty("id").GetGuid()).ShouldContain(id);
        (await client.GetFromJsonAsync<JsonElement>($"/api/appointments/staff/{StaffId}")).EnumerateArray()
            .Select(a => a.GetProperty("id").GetGuid()).ShouldContain(id);

        var from = Uri.EscapeDataString(start.AddDays(-1).ToString("O"));
        var to = Uri.EscapeDataString(start.AddDays(1).ToString("O"));
        var range = await client.GetAsync($"/api/appointments/date-range?startDate={from}&endDate={to}&patientId={PatientId}");
        range.StatusCode.ShouldBe(HttpStatusCode.OK, await range.Content.ReadAsStringAsync());
        (await range.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().Select(a => a.GetProperty("id").GetGuid()).ShouldContain(id);

        (await client.PostAsync($"/api/appointments/{id}/confirm", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StatusOfAsync(client, id)).ShouldBe("Confirmed");

        (await client.PostAsync($"/api/appointments/{id}/complete", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StatusOfAsync(client, id)).ShouldBe("Completed");
    }

    /// <summary>
    /// Création : 201 + <c>Location</c>. Non-régression D9 étendue : la détection de chevauchement répondait 500 (<c>a.Status.Value</c> non traduisible par EF Core).
    /// </summary>
    [Fact]
    public async Task Given_ValidRequest_When_CreateAppointment_Then_201Created()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, Roles.Receptionist);
        var start = StartIn(10);

        var created = await host.Client.PostAsJsonAsync("/api/appointments", new { patientId = PatientId, staffId = StaffId, staffCode = "DOC", startTime = start, endTime = start.AddMinutes(30), notes = "Premier rendez-vous" });

        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        created.Headers.Location.ShouldNotBeNull();
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        created.Headers.Location!.ToString().ShouldEndWith($"/{body.GetProperty("id").GetGuid()}");
        body.GetProperty("status").GetString().ShouldBe("Scheduled");
    }

    /// <summary>
    /// Créneau déjà occupé pour le même membre du personnel : 409 en <c>application/problem+json</c>.
    /// Non-régression D9 étendue (même cause que la création : 500 au lieu de 409).
    /// </summary>
    [Fact]
    public async Task Given_OverlappingSlotForSameStaff_When_CreateAppointment_Then_409ProblemJson()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, Roles.Receptionist);
        var start = StartIn(10);
        await CreateViaApiAsync(host.Client, start);

        var response = await host.Client.PostAsJsonAsync("/api/appointments", new { patientId = Guid.NewGuid(), staffId = StaffId, staffCode = "DOC", startTime = start.AddMinutes(10), endTime = start.AddMinutes(40) });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, await response.Content.ReadAsStringAsync());
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    /// <summary>
    /// Report : 200 avec le nouveau créneau. Non-régression D9 étendue (même cause : la détection de chevauchement échouait en 500).
    /// </summary>
    [Fact]
    public async Task Given_CreatedAppointment_When_Reschedule_Then_200WithNewSlot()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, Roles.Receptionist);
        var start = StartIn(10);
        var id = await CreateViaApiAsync(host.Client, start);
        var newStart = start.AddDays(1);

        var rescheduled = await host.Client.PutAsJsonAsync($"/api/appointments/{id}/reschedule", new { newStartTime = newStart, newEndTime = newStart.AddMinutes(45) });

        rescheduled.StatusCode.ShouldBe(HttpStatusCode.OK, await rescheduled.Content.ReadAsStringAsync());
        (await rescheduled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("startTime").GetDateTime().ToUniversalTime().ShouldBe(newStart, TimeSpan.FromSeconds(1));
        // Relecture : le report doit être persisté, pas seulement renvoyé par la réponse du PUT.
        (await host.Client.GetFromJsonAsync<JsonElement>($"/api/appointments/{id}")).GetProperty("startTime").GetDateTime().ToUniversalTime().ShouldBe(newStart, TimeSpan.FromSeconds(1));
    }

    /// <summary>
    /// Mise à jour des notes : 204 puis lecture de la nouvelle valeur.
    /// Non-régression D9 étendue : <c>UpdateAppointmentNotesCommandHandler</c> n'appelait pas <c>IUnitOfWork.SaveChangesAsync</c> ;
    /// le PUT répondait 204 mais la note n'était pas enregistrée.
    /// </summary>
    [Fact]
    public async Task Given_CreatedAppointment_When_UpdateNotes_Then_NotesArePersisted()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, Roles.Receptionist);
        var id = await CreateViaApiAsync(host.Client, StartIn(10));

        var notes = await host.Client.PutAsJsonAsync($"/api/appointments/{id}/notes", new { notes = "Notes mises à jour" });

        notes.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await host.Client.GetFromJsonAsync<JsonElement>($"/api/appointments/{id}")).GetProperty("notes").GetString().ShouldBe("Notes mises à jour");
    }

    /// <summary>Annulation d'un rendez-vous planifié, avec motif.</summary>
    [Fact]
    public async Task Given_ScheduledAppointment_When_Cancel_Then_204AndStatusCancelled()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, Roles.Receptionist);
        var id = await CreateViaApiAsync(host.Client, StartIn(10));

        var cancelled = await host.Client.PostAsJsonAsync($"/api/appointments/{id}/cancel", new { reason = "Patient indisponible" });

        cancelled.StatusCode.ShouldBe(HttpStatusCode.NoContent, await cancelled.Content.ReadAsStringAsync());
        var read = await host.Client.GetFromJsonAsync<JsonElement>($"/api/appointments/{id}");
        read.GetProperty("status").GetString().ShouldBe("Cancelled");
        read.GetProperty("cancellationReason").GetString().ShouldBe("Patient indisponible");
    }

    /// <summary>Absence : seule une confirmation préalable permet le no-show.</summary>
    [Fact]
    public async Task Given_ConfirmedAppointment_When_MarkNoShow_Then_204AndStatusNoShow()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, Roles.Receptionist);
        var id = await CreateViaApiAsync(host.Client, StartIn(10));
        (await host.Client.PostAsync($"/api/appointments/{id}/confirm", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var noShow = await host.Client.PostAsync($"/api/appointments/{id}/no-show", null);

        noShow.StatusCode.ShouldBe(HttpStatusCode.NoContent, await noShow.Content.ReadAsStringAsync());
        (await StatusOfAsync(host.Client, id)).ShouldBe("NoShow");
    }

    /// <summary>Transition invalide (clôturer un rendez-vous seulement planifié) : 400 en <c>application/problem+json</c>, statut inchangé.</summary>
    [Fact]
    public async Task Given_ScheduledAppointment_When_Complete_Then_400ProblemJsonAndStatusUnchanged()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, Roles.Receptionist);
        var id = await CreateViaApiAsync(host.Client, StartIn(10));

        var response = await host.Client.PostAsync($"/api/appointments/{id}/complete", null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        (await StatusOfAsync(host.Client, id)).ShouldBe("Scheduled");
    }

    /// <summary>Transition invalide (confirmer un rendez-vous annulé) : 400 en <c>application/problem+json</c>.</summary>
    [Fact]
    public async Task Given_CancelledAppointment_When_Confirm_Then_400ProblemJson()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, Roles.Receptionist);
        var id = await CreateViaApiAsync(host.Client, StartIn(10));
        (await host.Client.PostAsJsonAsync($"/api/appointments/{id}/cancel", new { reason = "Annulation" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await host.Client.PostAsync($"/api/appointments/{id}/confirm", null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_UnknownId_When_GetAppointment_Then_404ProblemJson()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, Roles.Receptionist);

        var response = await host.Client.GetAsync($"/api/appointments/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_StartTimeInThePast_When_CreateAppointment_Then_400ProblemJson()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, Roles.Receptionist);
        var start = DateTime.UtcNow.AddDays(-1);

        var response = await host.Client.PostAsJsonAsync("/api/appointments", new { patientId = PatientId, staffId = StaffId, staffCode = "DOC", startTime = start, endTime = start.AddMinutes(30) });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }
}
