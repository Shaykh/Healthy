using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shouldly;

namespace Healthy.E2E.Tests.Seed;

/// <summary>
/// Volet « réservation » du jeu de recette (itération 16, D18), <b>par l'API</b> de la Gateway et idempotent : patients et personne à charge, trois rendez-vous
/// futurs, un rendez-vous passé, une inscription en liste d'attente, un établissement sans paiement sur place et une fiche non publiée. S'exécute après
/// <see cref="RunAsync"/>.
/// </summary>
public sealed partial class RecetteSeeder
{
    private static readonly TimeSpan PastStartTimeout = TimeSpan.FromMinutes(12);

    /// <summary>Résultat du volet réservation, pour les contrôles.</summary>
    public sealed record BookingSeed(
        string PatientToken, Guid PatientId, Guid DependentId, string WaitlistToken,
        Guid ReferenceProfessionalId, Guid PastProfessionalId,
        Guid NoPaymentProfessionalId, Guid NoPaymentSiteId, Guid NoPaymentActId,
        Guid UnpublishedProfessionalId, Guid UnpublishedSiteId, Guid UnpublishedActId);

    /// <summary>Exécute le volet réservation. Le rendez-vous passé demande, au premier passage, quelques minutes d'attente (début du créneau).</summary>
    public async Task<BookingSeed> RunBookingAsync()
    {
        var publisher = new ProfessionalPublisher(_fixture);
        var (patientId, patientToken) = await EnsurePatientAsync(publisher, BookingDataSet.Patient);
        var (_, waitlistToken) = await EnsurePatientAsync(publisher, BookingDataSet.WaitlistPatient);
        var dependentId = await EnsureDependentAsync(publisher, patientToken);
        var noPayment = await EnsureNoOnSitePaymentAsync();
        var unpublished = await EnsureUnpublishedProfessionalAsync();

        var reference = BookingDataSet.Reference;
        var referenceId = _professionalIds[reference.ProfessionalIndex];
        await EnsureFutureAppointmentsAsync(publisher, patientToken, patientId, referenceId,
            _siteIds[reference.EstablishmentIndex], _actIds[(reference.ProfessionalIndex, reference.EstablishmentIndex, reference.ActLabel)]);
        await EnsureWaitlistEntryAsync(publisher, waitlistToken, referenceId);
        // En dernier : la seule étape qui attend le passage de l'heure ; les projections des étapes précédentes se propagent pendant ce temps.
        await EnsurePastAppointmentAsync(publisher, patientToken);

        return new BookingSeed(
            patientToken, patientId, dependentId, waitlistToken,
            referenceId, _professionalIds[BookingDataSet.Past.ProfessionalIndex],
            _professionalIds[BookingDataSet.NoOnSitePaymentRule.ProfessionalIndex], _siteIds[BookingDataSet.NoOnSitePaymentRule.EstablishmentIndex], noPayment,
            unpublished.ProfessionalId, unpublished.SiteId, unpublished.ActId);
    }

    // ---- Patients ---------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Connexion par code SMS (5 envois par heure et par numéro, RG-002), profil et consentements créés au besoin.</summary>
    private async Task<(Guid PatientId, string Token)> EnsurePatientAsync(ProfessionalPublisher publisher, SeedPatient patient)
    {
        var session = await PatientOtpLogin.SignInWithTokensAsync(_fixture.KeycloakBaseUrl, patient.Phone);
        var me = await publisher.SendAsync(session.AccessToken, HttpMethod.Get, "/api/v1/patients/me");
        if (me.StatusCode != HttpStatusCode.OK)
        {
            me = await publisher.SendAsync(session.AccessToken, HttpMethod.Put, "/api/v1/patients/me", new
            {
                firstName = patient.FirstName,
                lastName = patient.LastName,
                dateOfBirth = patient.DateOfBirth,
                gender = patient.Gender,
                communeCode = "cocody",
                address = "Adresse fictive du jeu de recette",
                emergencyContact = new { name = "Contact fictif", phone = "+2250700000099" }
            });
        }

        me.StatusCode.ShouldBe(HttpStatusCode.OK, await me.Content.ReadAsStringAsync());
        var id = (await ReadAsync(me)).GetProperty("id").GetGuid();
        var current = session;
        await EventuallyAsync($"claim 'patient_id' of {patient.FirstName}", async () =>
        {
            if (Claims(current.AccessToken).TryGetProperty("patient_id", out var claim) && claim.GetString() == id.ToString())
                return true;
            var (status, tokens) = await PatientOtpLogin.RefreshAsync(_fixture.KeycloakBaseUrl, current.RefreshToken);
            status.ShouldBe(HttpStatusCode.OK);
            current = tokens!;
            return false;
        });

        var token = PatientOtpLogin.Track(_fixture.Tokens, _fixture.KeycloakBaseUrl, current);
        await EnsureConsentsAsync(publisher, token);
        return (id, token);
    }

    private static async Task EnsureConsentsAsync(ProfessionalPublisher publisher, string token)
    {
        var mine = await publisher.SendAsync(token, HttpMethod.Get, "/api/v1/consents/me");
        mine.StatusCode.ShouldBe(HttpStatusCode.OK, await mine.Content.ReadAsStringAsync());
        if ((await ReadAsync(mine)).GetProperty("consentsComplete").GetBoolean())
            return;

        var requirements = await publisher.SendAsync(token, HttpMethod.Get, "/api/v1/consents/requirements");
        requirements.StatusCode.ShouldBe(HttpStatusCode.OK, await requirements.Content.ReadAsStringAsync());
        foreach (var item in (await ReadAsync(requirements)).GetProperty("items").EnumerateArray())
        {
            var kind = item.GetProperty("kind").GetString();
            if (kind is not ("terms_of_use" or "data_processing"))
                continue;
            var granted = await publisher.SendAsync(token, HttpMethod.Post, "/api/v1/consents", new { kind, version = item.GetProperty("version").GetString() }, idempotent: true);
            granted.StatusCode.ShouldBe(HttpStatusCode.Created, await granted.Content.ReadAsStringAsync());
        }
    }

    private static async Task<Guid> EnsureDependentAsync(ProfessionalPublisher publisher, string token)
    {
        var listed = await publisher.SendAsync(token, HttpMethod.Get, "/api/v1/patients/me/dependents");
        listed.StatusCode.ShouldBe(HttpStatusCode.OK, await listed.Content.ReadAsStringAsync());
        var dependent = BookingDataSet.Dependent;
        var existing = (await ReadAsync(listed)).EnumerateArray().FirstOrDefault(d => d.GetProperty("firstName").GetString() == dependent.FirstName);
        if (existing.ValueKind == JsonValueKind.Object)
            return existing.GetProperty("id").GetGuid();

        var created = await publisher.SendAsync(token, HttpMethod.Post, "/api/v1/patients/me/dependents",
            new { firstName = dependent.FirstName, lastName = dependent.LastName, dateOfBirth = dependent.DateOfBirth, gender = dependent.Gender, relationship = "child", legalRepresentative = true },
            idempotent: true);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        return (await ReadAsync(created)).GetProperty("id").GetGuid();
    }

    // ---- Établissement sans paiement sur place et fiche non publiée -------------------------------------------------------------------------------

    private async Task<Guid> EnsureNoOnSitePaymentAsync()
    {
        var rule = BookingDataSet.NoOnSitePaymentRule;
        await EnsureRuleAsync(rule);
        await UpdateSettingsAsync(rule.EstablishmentIndex, settings => settings["onSitePaymentAllowed"] = false);
        return _actIds[(rule.ProfessionalIndex, rule.EstablishmentIndex, rule.ActLabels.Single())];
    }

    /// <summary>Lit les paramètres de l'établissement et les enregistre (nouvelle version) seulement s'ils changent.</summary>
    private async Task UpdateSettingsAsync(int establishmentIndex, Action<JsonObject> change)
    {
        var establishmentId = _establishmentIds[establishmentIndex];
        var admin = await AdminTokenAsync(establishmentIndex);
        var path = $"/api/v1/establishments/{establishmentId}/settings";
        var current = await SendAsync(admin, HttpMethod.Get, path, establishment: establishmentId);
        current.StatusCode.ShouldBe(HttpStatusCode.OK, await current.Content.ReadAsStringAsync());
        var settings = JsonNode.Parse(await current.Content.ReadAsStringAsync())!.AsObject();
        var before = settings.ToJsonString();
        change(settings);
        if (settings.ToJsonString() == before)
            return;

        var updated = await SendAsync(admin, HttpMethod.Put, path, settings, establishment: establishmentId);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
    }

    private async Task<(Guid ProfessionalId, Guid SiteId, Guid ActId)> EnsureUnpublishedProfessionalAsync()
    {
        var professional = BookingDataSet.UnpublishedProfessional;
        var verifier = await _fixture.RequestProfessionalTokenAsync(Setting("SeedVerifierUsername", "platform-verifier"), Setting("SeedVerifierPassword", "pro-dev-password"));
        var platformAdmin = await _fixture.RequestProfessionalTokenAsync(Setting("SeedAdminUsername", "platform-admin"), Setting("SeedAdminPassword", "pro-dev-password"));
        await EnsureVerifiedProfessionalAsync(professional, verifier, new SeedAccountResolver(new HttpAccountGateway(this, platformAdmin)));
        var professionalId = _professionalIds[professional.Index];

        var token = await _fixture.RequestProfessionalTokenAsync(professional.Email, ProPassword);
        var existing = (await ListMineAsync(token)).FirstOrDefault(e => e.GetProperty("name").GetString() == BookingDataSet.UnpublishedEstablishmentName);
        Guid establishmentId;
        if (existing.ValueKind == JsonValueKind.Undefined)
        {
            var created = await SendAsync(token, HttpMethod.Post, "/api/v1/establishments",
                new { name = BookingDataSet.UnpublishedEstablishmentName, kind = "practice", legalId = "CI-SEED-E07", phone = "+2250700000207" }, idempotent: true);
            created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
            establishmentId = (await ReadAsync(created)).GetProperty("id").GetGuid();
        }
        else
        {
            establishmentId = existing.GetProperty("id").GetGuid();
        }

        token = await RefreshUntilAsync(professional.Email, claims => HasAdminRole(claims, establishmentId), "establishments");

        var sites = (await ReadAsync(await SendAsync(token, HttpMethod.Get, $"/api/v1/establishments/{establishmentId}/sites", establishment: establishmentId))).EnumerateArray().ToList();
        Guid siteId;
        if (sites.Count == 0)
        {
            var site = await SendAsync(token, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/sites",
                new { name = "Site principal", communeCode = "cocody", landmark = "Adresse fictive du jeu de recette", openingHours = new { tuesday = new[] { "08:00-17:00" } } },
                idempotent: true, establishment: establishmentId);
            site.StatusCode.ShouldBe(HttpStatusCode.Created, await site.Content.ReadAsStringAsync());
            siteId = (await ReadAsync(site)).GetProperty("id").GetGuid();
        }
        else
        {
            siteId = sites[0].GetProperty("id").GetGuid();
        }

        var actId = await EnsureActAsync(token, establishmentId, professionalId, BookingDataSet.UnpublishedActLabel, 30);
        await EnsureRuleForAsync(token, establishmentId, professionalId, siteId, actId, weekday: 2, "14:00", "17:00");
        return (professionalId, siteId, actId);
    }

    private async Task<Guid> EnsureActAsync(string token, Guid establishmentId, Guid professionalId, string label, int durationMinutes)
    {
        var existing = (await ListActsAsync(token, establishmentId))
            .FirstOrDefault(a => a.GetProperty("professionalId").GetGuid() == professionalId && a.GetProperty("label").GetString() == label);
        if (existing.ValueKind == JsonValueKind.Object)
            return existing.GetProperty("id").GetGuid();

        var created = await SendAsync(token, HttpMethod.Post, "/api/v1/acts",
            new { professionalId, label, durationMinutes, feeXof = 5000, depositXof = 0, cmuCovered = false, onlineBooking = true },
            idempotent: true, establishment: establishmentId);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        return (await ReadAsync(created)).GetProperty("id").GetGuid();
    }

    private async Task<List<JsonElement>> ListRulesAsync(string token, Guid establishmentId, Guid professionalId, Guid siteId)
    {
        var listed = await ProjectedAsync("rules of the booking data set",
            () => SendAsync(token, HttpMethod.Get, $"/api/v1/availability-rules?professionalId={professionalId}&siteId={siteId}", establishment: establishmentId));
        listed.StatusCode.ShouldBe(HttpStatusCode.OK, await listed.Content.ReadAsStringAsync());
        return (await ReadAsync(listed)).EnumerateArray().ToList();
    }

    private async Task EnsureRuleForAsync(string token, Guid establishmentId, Guid professionalId, Guid siteId, Guid actId, int weekday, string startTime, string endTime)
    {
        if ((await ListRulesAsync(token, establishmentId, professionalId, siteId)).Any(r => r.GetProperty("weekday").GetInt32() == weekday))
            return;

        var created = await ProjectedAsync("creation of a rule of the booking data set", () => SendAsync(token, HttpMethod.Post, "/api/v1/availability-rules",
            new { professionalId, siteId, weekday, startTime, endTime, actIds = new[] { actId }, onlineBooking = true }, idempotent: true, establishment: establishmentId));
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
    }

    // ---- Rendez-vous et liste d'attente -----------------------------------------------------------------------------------------------------------

    /// <summary>Rendez-vous confirmés du patient avec un praticien, à venir (<c>upcoming</c>) ou passés (<c>past</c>).</summary>
    public static async Task<List<JsonElement>> ListAppointmentsAsync(ProfessionalPublisher publisher, string token, string scope, Guid patientId, Guid professionalId)
    {
        var response = await publisher.SendAsync(token, HttpMethod.Get, $"/api/v1/appointments/mine?scope={scope}&patientId={patientId}&pageSize=100");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await ReadAsync(response)).GetProperty("items").EnumerateArray()
            .Where(a => a.GetProperty("professionalId").GetGuid() == professionalId && a.GetProperty("status").GetString() == "confirmed")
            .ToList();
    }

    private static async Task BookAsync(ProfessionalPublisher publisher, string token, Guid professionalId, Guid siteId, Guid actId, ProfessionalPublisher.SlotRow slot)
    {
        var booked = await ProfessionalPublisher.WhenEligibleAsync(() => publisher.SendAsync(token, HttpMethod.Post, "/api/v1/appointments", new
        {
            professionalId,
            siteId,
            actId,
            start = slot.Start.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            slotId = slot.Id,
            paymentMode = "on_site"
        }, idempotent: true));
        booked.StatusCode.ShouldBe(HttpStatusCode.Created, await booked.Content.ReadAsStringAsync());
    }

    private static async Task EnsureFutureAppointmentsAsync(ProfessionalPublisher publisher, string token, Guid patientId, Guid professionalId, Guid siteId, Guid actId)
    {
        var upcoming = await ListAppointmentsAsync(publisher, token, "upcoming", patientId, professionalId);
        var missing = BookingDataSet.FutureAppointments - upcoming.Count;
        if (missing <= 0)
            return;

        // Un rendez-vous par jour, sur des jours que la patiente n'occupe pas déjà.
        var takenDays = upcoming.Select(a => a.GetProperty("start").GetDateTimeOffset().UtcDateTime.Date).ToHashSet();
        var now = DateTimeOffset.UtcNow;
        var slots = await publisher.SlotsAsync(professionalId, actId, now.AddDays(1), now.AddDays(31), untilNotEmpty: true);
        var chosen = slots.GroupBy(s => s.Start.UtcDateTime.Date).Where(g => !takenDays.Contains(g.Key)).OrderBy(g => g.Key).Take(missing).Select(g => g.First()).ToList();
        chosen.Count.ShouldBe(missing, "the reference practitioner must offer enough days with a free slot");
        foreach (var slot in chosen)
            await BookAsync(publisher, token, professionalId, siteId, actId, slot);
    }

    private static async Task EnsureWaitlistEntryAsync(ProfessionalPublisher publisher, string token, Guid professionalId)
    {
        var listed = await publisher.SendAsync(token, HttpMethod.Get, "/api/v1/waitlist/mine");
        listed.StatusCode.ShouldBe(HttpStatusCode.OK, await listed.Content.ReadAsStringAsync());
        if ((await ReadAsync(listed)).EnumerateArray().Any(e => e.GetProperty("professionalId").GetGuid() == professionalId))
            return;

        var joined = await ProfessionalPublisher.WhenEligibleAsync(() => publisher.SendAsync(token, HttpMethod.Post, "/api/v1/waitlist", new { professionalId }, idempotent: true));
        joined.StatusCode.ShouldBe(HttpStatusCode.Created, await joined.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Rendez-vous passé sans écriture en base ni horloge simulée : délai minimal nul, acte de 5 minutes et plage temporaire couvrant les prochaines minutes,
    /// réservation du premier créneau, remise en état (plage supprimée, délai d'origine), puis attente de l'heure de début.
    /// </summary>
    private async Task EnsurePastAppointmentAsync(ProfessionalPublisher publisher, string patientToken)
    {
        var target = BookingDataSet.Past;
        var establishmentId = _establishmentIds[target.EstablishmentIndex];
        var professionalId = _professionalIds[target.ProfessionalIndex];
        var siteId = _siteIds[target.EstablishmentIndex];
        var patientId = Guid.Parse(Claims(patientToken).GetProperty("patient_id").GetString()!);
        if ((await ListAppointmentsAsync(publisher, patientToken, "past", patientId, professionalId)).Count > 0)
            return;

        var upcoming = await ListAppointmentsAsync(publisher, patientToken, "upcoming", patientId, professionalId);
        DateTimeOffset start;
        if (upcoming.Count > 0)
        {
            start = upcoming[0].GetProperty("start").GetDateTimeOffset();
        }
        else
        {
            var admin = await AdminTokenAsync(target.EstablishmentIndex);
            var actId = await EnsureActAsync(admin, establishmentId, professionalId, target.ActLabel, BookingDataSet.PastActDurationMinutes);
            var originalNotice = await ReadNoticeAsync(target.EstablishmentIndex);
            try
            {
                await UpdateSettingsAsync(target.EstablishmentIndex, settings => settings["minimumNoticeHours"] = 0);
                var now = DateTimeOffset.UtcNow;
                foreach (var day in new[] { now.UtcDateTime.Date, now.AddMinutes(30).UtcDateTime.Date }.Distinct())
                    await EnsureRuleForAsync(admin, establishmentId, professionalId, siteId, actId, day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek, "00:00", "23:55");

                // Le créneau doit encore être futur à la réservation : marge d'une demi-minute.
                var slot = await SeedWait.UntilAsync(
                    "a free slot within the next minutes (notice 0 projected in Appointment)",
                    async () => (await publisher.SlotsAsync(professionalId, actId, DateTimeOffset.UtcNow.AddSeconds(30), DateTimeOffset.UtcNow.AddMinutes(20))).FirstOrDefault(),
                    found => found is not null,
                    _ => "no slot served");
                await BookAsync(publisher, patientToken, professionalId, siteId, actId, slot!);
                start = slot!.Start;
            }
            finally
            {
                // Le délai d'origine n'est jamais nul dans le jeu : une exécution interrompue est réparée par la relance.
                await UpdateSettingsAsync(target.EstablishmentIndex, settings => settings["minimumNoticeHours"] = originalNotice == 0 ? 2 : originalNotice);
                foreach (var rule in await ListRulesAsync(admin, establishmentId, professionalId, siteId))
                {
                    var deleted = await SendAsync(admin, HttpMethod.Delete, $"/api/v1/availability-rules/{rule.GetProperty("id").GetGuid()}", establishment: establishmentId);
                    deleted.IsSuccessStatusCode.ShouldBeTrue(await deleted.Content.ReadAsStringAsync());
                }
            }
        }

        await SeedWait.UntilAsync(
            $"the appointment of {start:O} has started and is listed in the past ones",
            () => ListAppointmentsAsync(publisher, patientToken, "past", patientId, professionalId),
            past => past.Count > 0,
            _ => "still upcoming",
            timeout: PastStartTimeout,
            interval: TimeSpan.FromSeconds(10));
    }

    private async Task<int> ReadNoticeAsync(int establishmentIndex)
    {
        var establishmentId = _establishmentIds[establishmentIndex];
        var current = await SendAsync(await AdminTokenAsync(establishmentIndex), HttpMethod.Get, $"/api/v1/establishments/{establishmentId}/settings", establishment: establishmentId);
        current.StatusCode.ShouldBe(HttpStatusCode.OK, await current.Content.ReadAsStringAsync());
        return (await ReadAsync(current)).GetProperty("minimumNoticeHours").GetInt32();
    }
}
