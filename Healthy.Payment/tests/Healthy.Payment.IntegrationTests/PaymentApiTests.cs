using System.Net;
using System.Text.Json;
using Healthy.Payment.Infrastructure.Persistence;
using Healthy.Payment.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing.Containers;
using Npgsql;
using Shouldly;
using static Healthy.Payment.IntegrationTests.Infrastructure.PaymentHost;

namespace Healthy.Payment.IntegrationTests;

/// <summary>Parcours de l'API réelle sur PostgreSQL : initiation, notification, rattrapage, remboursements, champs réservés, supervision.</summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PaymentApiTests(PostgreSqlFixture postgres) : IAsyncLifetime
{
    private PaymentHost _host = null!;
    private readonly Guid _establishment = Guid.NewGuid();
    private readonly Guid _patient = Guid.NewGuid();

    public async Task InitializeAsync() => _host = await PaymentHost.StartAsync(postgres);

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private async Task<(Guid Appointment, JsonElement Payment)> InitiateAsync(string channel = "orange", string? phone = "+2250700000010")
    {
        var appointment = await _host.RequestPaymentAsync(_establishment, _patient);
        var response = await _host.PayAsync(_patient, appointment, channel, phone);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (appointment, await JsonAsync(response));
    }

    private static Guid IdOf(JsonElement payment) => payment.GetProperty("id").GetGuid();

    private static string Status(JsonElement payment) => payment.GetProperty("status").GetString()!;

    private static string Reference(JsonElement payment) => payment.GetProperty("providerReference").GetString()!;

    private Task<JsonElement> GetAsync(Caller caller, Guid id) => _host.ReadAsync(caller, $"/api/v1/payments/{id}");

    /// <summary>Paiement réussi et rendez-vous confirmé, comme dans la chaîne réelle.</summary>
    private async Task<JsonElement> SucceededPaymentAsync()
    {
        var (appointment, payment) = await InitiateAsync();
        _host.Clock.Advance(TimeSpan.FromSeconds(10));
        (await _host.NotifyAsync(Reference(payment))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await _host.BookedAsync(_establishment, appointment, _patient);
        return await GetAsync(Caller.PatientOf(_patient), IdOf(payment));
    }

    private async Task SettleRefundsAsync()
    {
        await _host.FollowUpRefundsAsync();
        _host.Clock.Advance(TimeSpan.FromSeconds(40));
        await _host.FollowUpRefundsAsync();
    }

    [Fact]
    public async Task Given_PayableAppointment_When_PayingThenNotified_Then_SucceededOnceAndPublishedOnce()
    {
        var (_, payment) = await InitiateAsync();
        Status(payment).ShouldBe("pending");
        payment.GetProperty("amountXof").GetInt32().ShouldBe(10_000);
        payment.GetProperty("payerPhoneMasked").GetString()!.ShouldNotContain("07000000");

        // Avant le délai : la notification seule ne confirme rien.
        (await _host.NotifyAsync(Reference(payment))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Status(await GetAsync(Caller.PatientOf(_patient), IdOf(payment))).ShouldBe("pending");

        _host.Clock.Advance(TimeSpan.FromSeconds(10));
        (await _host.NotifyAsync(Reference(payment))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _host.NotifyAsync(Reference(payment))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        Status(await GetAsync(Caller.PatientOf(_patient), IdOf(payment))).ShouldBe("succeeded");
        (await _host.OutboxCountAsync("payment.succeeded")).ShouldBe(1);
        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"PaymentEvents\" WHERE \"ToStatus\" = 'succeeded'")).ShouldBe(1);
        _host.Logs.Lines.ShouldNotContain(line => line.Contains("0700000010") || line.Contains(Reference(payment)));
    }

    [Fact]
    public async Task Given_Webhook_When_SignatureProviderOrReferenceIsWrong_Then_TheDocumentedAnswers()
    {
        var (_, payment) = await InitiateAsync();

        var badSignature = await _host.NotifyAsync(Reference(payment), "another-secret");
        badSignature.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await CodeAsync(badSignature)).ShouldBe("payment.invalid_signature");
        (await _host.NotifyAsync("SIM-unknown")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var unknown = await _host.SendAsync(null, HttpMethod.Post, "/api/v1/payments/webhooks/other", new { providerReference = "x" });
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(unknown)).ShouldBe("payment.unknown_provider");
    }

    [Fact]
    public async Task Given_Initiation_When_TheAppointmentIsNotPayable_Then_TheDocumentedCodes()
    {
        var unknown = await _host.PayAsync(_patient, Guid.NewGuid());
        (await CodeAsync(unknown)).ShouldBe("payment.appointment_not_ready");

        var appointment = await _host.RequestPaymentAsync(_establishment, _patient);
        var stranger = await _host.PayAsync(Guid.NewGuid(), appointment);
        stranger.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(stranger)).ShouldBe("payment.appointment_not_found");
        (await CodeAsync(await _host.PayAsync(_patient, appointment, "orange", "07"))).ShouldBe("payment.invalid_request");

        _host.Clock.Advance(TimeSpan.FromMinutes(16));
        (await CodeAsync(await _host.PayAsync(_patient, appointment))).ShouldBe("payment.appointment_not_payable");
    }

    [Fact]
    public async Task Given_Card_When_Reading_Then_RedirectUrlGoesToThePatientWhileOpenOnly()
    {
        var (_, payment) = await InitiateAsync("card", null);
        var id = IdOf(payment);
        payment.GetProperty("redirectUrl").GetString().ShouldStartWith("http://localhost");

        (await GetAsync(Caller.PatientOf(_patient), id)).TryGetProperty("redirectUrl", out _).ShouldBeTrue();
        (await _host.ReadAsync(Caller.PatientOf(_patient), "/api/v1/payments/mine")).GetProperty("items")[0].TryGetProperty("redirectUrl", out _).ShouldBeTrue();
        (await GetAsync(Caller.Billing(_establishment), id)).TryGetProperty("redirectUrl", out _).ShouldBeFalse();
        (await _host.ReadAsync(Caller.Billing(_establishment), "/api/v1/payments")).GetProperty("items")[0].TryGetProperty("redirectUrl", out _).ShouldBeFalse();
        (await _host.ReadAsync(Caller.Admin, "/api/v1/admin/payments")).GetProperty("items")[0].TryGetProperty("redirectUrl", out _).ShouldBeFalse();
        (await _host.ReadAsync(Caller.Admin, $"/api/v1/admin/payments/{id}")).TryGetProperty("redirectUrl", out _).ShouldBeFalse();

        _host.Clock.Advance(TimeSpan.FromSeconds(10));
        await _host.NotifyAsync(Reference(payment));
        (await GetAsync(Caller.PatientOf(_patient), id)).TryGetProperty("redirectUrl", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ManualRefund_When_ReadByEachCaller_Then_OnlyTheEstablishmentSeesTheReason()
    {
        var id = IdOf(await SucceededPaymentAsync());
        var refunded = await _host.SendAsync(Caller.Billing(_establishment), HttpMethod.Post, $"/api/v1/payments/{id}/refunds", new { amountXof = 4_000, reason = "geste commercial" });
        refunded.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await JsonAsync(refunded)).GetProperty("reason").GetString().ShouldBe("geste commercial");

        static bool HasReason(JsonElement payment) => payment.GetProperty("refunds")[0].TryGetProperty("reason", out _);
        var cumulated = new Caller(Patient: _patient, Establishment: _establishment);
        var reception = new Caller(Patient: _patient, Establishment: _establishment, EstablishmentRole: "reception");

        HasReason(await GetAsync(Caller.PatientOf(_patient), id)).ShouldBeFalse();
        HasReason(await GetAsync(Caller.Billing(_establishment), id)).ShouldBeTrue();
        HasReason((await _host.ReadAsync(Caller.Billing(_establishment), "/api/v1/payments")).GetProperty("items")[0]).ShouldBeTrue();
        // Profils cumulés : la route « mine » reste la vue patient, même avec X-Establishment-Id ; la fiche suit le droit sur l'établissement actif.
        HasReason((await _host.ReadAsync(cumulated, "/api/v1/payments/mine")).GetProperty("items")[0]).ShouldBeFalse();
        HasReason(await GetAsync(cumulated, id)).ShouldBeTrue();
        HasReason(await GetAsync(reception, id)).ShouldBeFalse();
        HasReason(await _host.ReadAsync(Caller.Admin, $"/api/v1/admin/payments/{id}")).ShouldBeFalse();
        (await GetAsync(Caller.PatientOf(_patient), id)).TryGetProperty("providerFeeXof", out _).ShouldBeFalse();
        _host.Logs.Lines.ShouldNotContain(line => line.Contains("geste commercial"));
    }

    [Fact]
    public async Task Given_OtherPatientOrEstablishment_When_Reading_Then_NothingIsRevealed()
    {
        var id = IdOf(await SucceededPaymentAsync());
        var other = Guid.NewGuid();

        (await CodeAsync(await _host.SendAsync(Caller.PatientOf(other), HttpMethod.Get, $"/api/v1/payments/{id}"))).ShouldBe("payment.not_found");
        (await CodeAsync(await _host.SendAsync(Caller.Billing(other), HttpMethod.Get, $"/api/v1/payments/{id}"))).ShouldBe("payment.not_found");
        (await CodeAsync(await _host.SendAsync(Caller.PatientOf(other), HttpMethod.Get, $"/api/v1/payments/mine?patientId={_patient}"))).ShouldBe("payment.patient_not_found");
        (await _host.ReadAsync(Caller.PatientOf(other), "/api/v1/payments/mine")).GetProperty("totalCount").GetInt32().ShouldBe(0);
        (await _host.ReadAsync(Caller.Billing(other), "/api/v1/payments")).GetProperty("totalCount").GetInt32().ShouldBe(0);
        var refund = await _host.SendAsync(Caller.Billing(other), HttpMethod.Post, $"/api/v1/payments/{id}/refunds", new { amountXof = 1, reason = "x" });
        (await CodeAsync(refund)).ShouldBe("payment.not_found");
        (await _host.SendAsync(Caller.PatientOf(_patient), HttpMethod.Get, "/api/v1/admin/payments")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _host.SendAsync(Caller.PatientOf(_patient), HttpMethod.Get, "/api/v1/payments")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_GuardianAndDependent_When_PayingAndListing_Then_TheGuardianActsForTheDependent()
    {
        var child = Guid.NewGuid();
        await _host.ConsumeAsync(new DependentAddedIntegrationEvent
        {
            DependentPatientId = child,
            GuardianPatientId = _patient,
            Relationship = "parent",
            LegalRepresentative = true,
            GuardianKind = "legal_representative",
            OccurredOn = _host.Clock.UtcNow
        });
        var appointment = await _host.RequestPaymentAsync(_establishment, child, bookedBy: _patient);

        (await _host.PayAsync(_patient, appointment)).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await _host.ReadAsync(Caller.PatientOf(_patient), $"/api/v1/payments/mine?patientId={child}")).GetProperty("totalCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task Given_NotificationLost_When_Reconciled_Then_Succeeded()
    {
        var (_, payment) = await InitiateAsync(phone: "+2250700000005");
        _host.Clock.Advance(TimeSpan.FromMinutes(3));

        await _host.ReconcileAsync();

        Status(await GetAsync(Caller.PatientOf(_patient), IdOf(payment))).ShouldBe("succeeded");
        (await _host.OutboxCountAsync("payment.succeeded")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_Refusal_When_Reconciled_Then_FailedAndANewAttemptIsAccepted()
    {
        var (appointment, payment) = await InitiateAsync(phone: "+2250700000001");
        _host.Clock.Advance(TimeSpan.FromMinutes(3));

        await _host.ReconcileAsync();

        var read = await GetAsync(Caller.PatientOf(_patient), IdOf(payment));
        Status(read).ShouldBe("failed");
        read.GetProperty("failureReason").GetString().ShouldBe("declined");
        (await _host.OutboxCountAsync("payment.failed")).ShouldBe(1);
        (await _host.PayAsync(_patient, appointment, "mtn")).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Given_NotificationsAndReconciliationAtOnce_When_Settling_Then_ExactlyOneSuccess()
    {
        var (_, payment) = await InitiateAsync();
        _host.Clock.Advance(TimeSpan.FromMinutes(3));

        var notifications = Enumerable.Range(0, 4).Select(_ => _host.NotifyAsync(Reference(payment))).ToList();
        await Task.WhenAll(notifications.Cast<Task>().Append(_host.ReconcileAsync()).Append(_host.ReconcileAsync()));

        notifications.ShouldAllBe(n => n.Result.StatusCode == HttpStatusCode.NoContent);
        (await _host.OutboxCountAsync("payment.succeeded")).ShouldBe(1);
        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"PaymentEvents\" WHERE \"ToStatus\" = 'succeeded'")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_TwoInitiationsAtOnce_When_Paying_Then_OneTransactionOnly()
    {
        var appointment = await _host.RequestPaymentAsync(_establishment, _patient);

        var responses = await Task.WhenAll(_host.PayAsync(_patient, appointment), _host.PayAsync(_patient, appointment, "wave"));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        (await CodeAsync(responses.Single(r => r.StatusCode == HttpStatusCode.Conflict))).ShouldBe("payment.already_in_progress");
        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"PaymentTransactions\"")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_TwoFullRefundsAtOnce_When_Requested_Then_TheBalanceIsNeverExceeded()
    {
        var id = IdOf(await SucceededPaymentAsync());
        Task<HttpResponseMessage> Refund() =>
            _host.SendAsync(Caller.Billing(_establishment), HttpMethod.Post, $"/api/v1/payments/{id}/refunds", new { amountXof = 10_000, reason = "double" });

        var responses = await Task.WhenAll(Refund(), Refund());

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        (await CodeAsync(responses.Single(r => r.StatusCode == HttpStatusCode.Conflict))).ShouldBe("payment.refund_exceeds_balance");

        await SettleRefundsAsync();
        Status(await GetAsync(Caller.PatientOf(_patient), id)).ShouldBe("refunded");
        (await _host.OutboxCountAsync("payment.refunded")).ShouldBe(1);
    }

    /// <summary>
    /// Croisement forcé : les deux demandes attendent ensemble le verrou du rendez-vous, seule protection du plafond. Sans ce verrou, le test précédent peut passer par chance ; celui-ci échoue toujours.
    /// </summary>
    [Fact]
    public async Task Given_TheAppointmentLockHeld_When_TwoFullRefundsAreRequested_Then_BothWaitAndOnlyOneIsAccepted()
    {
        var paid = await SucceededPaymentAsync();
        var id = IdOf(paid);
        var key = PaymentTransactionRunner.LockKeyOf(paid.GetProperty("appointmentId").GetGuid());
        await using var connection = new NpgsqlConnection(_host.AdminConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("SELECT pg_advisory_xact_lock(@key)", connection, transaction))
        {
            hold.Parameters.AddWithValue("key", key);
            await hold.ExecuteNonQueryAsync();
        }

        Task<HttpResponseMessage> Refund() =>
            _host.SendAsync(Caller.Billing(_establishment), HttpMethod.Post, $"/api/v1/payments/{id}/refunds", new { amountXof = 10_000, reason = "double" });
        var requests = Task.WhenAll(Refund(), Refund());

        await WaitForWaitersAsync(2);
        requests.IsCompleted.ShouldBeFalse();
        await transaction.CommitAsync();

        var responses = await requests;
        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        (await CodeAsync(responses.Single(r => r.StatusCode == HttpStatusCode.Conflict))).ShouldBe("payment.refund_exceeds_balance");
        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"Refunds\"")).ShouldBe(1);
    }

    /// <summary>Attend que <paramref name="expected"/> transactions de cette base patientent sur un verrou consultatif.</summary>
    private async Task WaitForWaitersAsync(long expected)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        long waiting;
        do
        {
            waiting = await _host.ScalarAsync<long>(
                "SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted AND database = (SELECT oid FROM pg_database WHERE datname = current_database())");
            if (waiting < expected)
                await Task.Delay(50, CancellationToken.None);
        }
        while (waiting < expected && !timeout.IsCancellationRequested);

        waiting.ShouldBe(expected, "both requests must wait for the appointment lock");
    }

    [Fact]
    public async Task Given_PartialRefund_When_Settled_Then_StillSucceededWithTheRefundedAmount()
    {
        var id = IdOf(await SucceededPaymentAsync());
        await _host.SendAsync(Caller.Billing(_establishment), HttpMethod.Post, $"/api/v1/payments/{id}/refunds", new { amountXof = 4_000, reason = "partiel" });

        await SettleRefundsAsync();

        var read = await GetAsync(Caller.PatientOf(_patient), id);
        Status(read).ShouldBe("succeeded");
        read.GetProperty("refundedAmountXof").GetInt32().ShouldBe(4_000);
    }

    [Fact]
    public async Task Given_RefundRefusedByTheProvider_When_TriedThreeTimes_Then_FailedFlaggedAndTheAmountIsFreed()
    {
        var (_, payment) = await InitiateAsync(phone: "+2250700000004");
        var id = IdOf(payment);
        _host.Clock.Advance(TimeSpan.FromSeconds(10));
        await _host.NotifyAsync(Reference(payment));
        object body = new { amountXof = 10_000, reason = "annulation" };
        (await _host.SendAsync(Caller.Billing(_establishment), HttpMethod.Post, $"/api/v1/payments/{id}/refunds", body)).StatusCode.ShouldBe(HttpStatusCode.Created);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await SettleRefundsAsync();
            _host.Clock.Advance(TimeSpan.FromMinutes(6));
        }

        var supervised = await _host.ReadAsync(Caller.Admin, "/api/v1/admin/payments?alert=refund_failed");
        supervised.GetProperty("items")[0].GetProperty("refunds")[0].GetProperty("status").GetString().ShouldBe("failed");
        supervised.GetProperty("items")[0].GetProperty("alerts")[0].GetString().ShouldBe("refund_failed");
        (await _host.SendAsync(Caller.Billing(_establishment), HttpMethod.Post, $"/api/v1/payments/{id}/refunds", body)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private Task<long> SqlUpdateAsync(string update, params object[] parameters) =>
        _host.ScalarAsync<long>($"WITH changed AS ({update} RETURNING 1) SELECT count(*) FROM changed", parameters);

    private async Task FailRefundsAsync()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await SettleRefundsAsync();
            _host.Clock.Advance(TimeSpan.FromMinutes(6));
        }
    }

    private Task<HttpResponseMessage> RefundAsync(Guid payment, int amount) =>
        _host.SendAsync(Caller.Billing(_establishment), HttpMethod.Post, $"/api/v1/payments/{payment}/refunds", new { amountXof = amount, reason = "reprise" });

    private async Task<List<string>> AlertsOfAsync(Guid payment) =>
        (await _host.ReadAsync(Caller.Admin, $"/api/v1/admin/payments/{payment}")).GetProperty("alerts").EnumerateArray().Select(a => a.GetString()!).ToList();

    private async Task<int> CountByAlertAsync(string alert) =>
        (await _host.ReadAsync(Caller.Admin, $"/api/v1/admin/payments?alert={alert}")).GetProperty("totalCount").GetInt32();

    /// <summary>R2 : succès tardif dont le remboursement automatique échoue trois fois ; la demande manuelle est acceptée et solde les alertes.</summary>
    [Fact]
    public async Task Given_ALateSuccessWhoseAutomaticRefundFailed_When_RefundedByHand_Then_AcceptedAndTheAlertsClear()
    {
        var (_, payment) = await InitiateAsync(phone: "+2250700000004");
        var id = IdOf(payment);
        (await SqlUpdateAsync("UPDATE \"PaymentTransactions\" SET \"Status\" = 'failed', \"FailureReason\" = 'declined' WHERE \"Id\" = @p0", id)).ShouldBe(1);
        _host.Clock.Advance(TimeSpan.FromSeconds(10));
        await _host.NotifyAsync(Reference(payment));
        await FailRefundsAsync();
        (await AlertsOfAsync(id)).ShouldBe(["refund_failed", "success_not_applied"]);
        // Le simulateur refuserait encore : le scénario de la référence du paiement est changé pour la reprise.
        (await SqlUpdateAsync("UPDATE \"PaymentTransactions\" SET \"ProviderReference\" = replace(\"ProviderReference\", 'SIM-4-', 'SIM-0-') WHERE \"Id\" = @p0", id)).ShouldBe(1);

        (await RefundAsync(id, 10_000)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await SettleRefundsAsync();

        var read = await GetAsync(Caller.PatientOf(_patient), id);
        Status(read).ShouldBe("failed");
        read.GetProperty("refundedAmountXof").GetInt32().ShouldBe(10_000);
        (await AlertsOfAsync(id)).ShouldBeEmpty();
        (await CountByAlertAsync("refund_failed")).ShouldBe(0);
        (await CountByAlertAsync("success_not_applied")).ShouldBe(0);
        (await CodeAsync(await RefundAsync(id, 1))).ShouldBe("payment.not_refundable");
    }

    [Fact]
    public async Task Given_APaymentNeverCollected_When_RefundedByHand_Then_NotRefundable()
    {
        var (_, payment) = await InitiateAsync();

        (await CodeAsync(await RefundAsync(IdOf(payment), 1))).ShouldBe("payment.not_refundable");
    }

    /// <summary>R3 : la part d'un remboursement manuel en échec est redemandable, même après l'annulation qui n'a repris que le reste.</summary>
    [Fact]
    public async Task Given_AManualRefundThatFailsAfterACancellation_When_Requested_Then_ItsShareCanBeRefundedAgain()
    {
        var read = await SucceededPaymentAsync();
        var id = IdOf(read);
        var manual = (await JsonAsync(await RefundAsync(id, 4_000))).GetProperty("id").GetGuid();
        await _host.CancelAsync(_establishment, read.GetProperty("appointmentId").GetGuid(), _patient);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await _host.FollowUpRefundsAsync();
            (await SqlUpdateAsync("UPDATE \"Refunds\" SET \"ProviderReference\" = replace(\"ProviderReference\", 'SIMR-0-', 'SIMR-4-') WHERE \"Id\" = @p0", manual)).ShouldBe(1);
            _host.Clock.Advance(TimeSpan.FromSeconds(40));
            await _host.FollowUpRefundsAsync();
            _host.Clock.Advance(TimeSpan.FromMinutes(6));
        }

        (await GetAsync(Caller.PatientOf(_patient), id)).GetProperty("refundedAmountXof").GetInt32().ShouldBe(6_000);
        (await AlertsOfAsync(id)).ShouldBe(["refund_failed"]);

        (await RefundAsync(id, 4_000)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await SettleRefundsAsync();

        Status(await GetAsync(Caller.PatientOf(_patient), id)).ShouldBe("refunded");
        (await AlertsOfAsync(id)).ShouldBeEmpty();
        (await CountByAlertAsync("refund_failed")).ShouldBe(0);
    }

    /// <summary>R6 : un remboursement ni abouti ni échoué 24 heures après sa création est signalé.</summary>
    [Fact]
    public async Task Given_ARefundStillOpenAfterADay_When_Supervising_Then_ItIsFlagged()
    {
        var id = IdOf(await SucceededPaymentAsync());
        await RefundAsync(id, 4_000);
        _host.Clock.Advance(TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1));
        (await AlertsOfAsync(id)).ShouldBeEmpty();
        (await CountByAlertAsync("refund_pending_too_long")).ShouldBe(0);

        _host.Clock.Advance(TimeSpan.FromSeconds(2));

        (await AlertsOfAsync(id)).ShouldBe(["refund_pending_too_long"]);
        (await CountByAlertAsync("refund_pending_too_long")).ShouldBe(1);
        await SettleRefundsAsync();
        (await AlertsOfAsync(id)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_CancellationAndUnappliedPayment_When_InAnyOrderAndReplayed_Then_ExactlyOneFullRefund(bool cancellationFirst)
    {
        var (appointment, payment) = await InitiateAsync();
        var id = IdOf(payment);
        _host.Clock.Advance(TimeSpan.FromSeconds(10));
        await _host.NotifyAsync(Reference(payment));
        Task Unapplied() => _host.ConsumeAsync(new AppointmentPaymentUnappliedIntegrationEvent
        {
            EstablishmentId = _establishment,
            AppointmentId = appointment,
            PaymentId = id,
            ReasonCode = "appointment_cancelled"
        });
        Task Cancel() => _host.CancelAsync(_establishment, appointment, _patient);

        foreach (var step in cancellationFirst ? new[] { Cancel, Unapplied, Cancel, Unapplied } : [Unapplied, Cancel, Unapplied, Cancel])
            await step();
        await SettleRefundsAsync();

        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"Refunds\"")).ShouldBe(1);
        Status(await GetAsync(Caller.PatientOf(_patient), id)).ShouldBe("refunded");
        (await _host.OutboxCountAsync("payment.refunded")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_CancellationBeforeTheSuccess_When_TheSuccessArrives_Then_RefundedFullyOnce()
    {
        var (appointment, payment) = await InitiateAsync();
        await _host.CancelAsync(_establishment, appointment, _patient);
        _host.Clock.Advance(TimeSpan.FromSeconds(10));

        await _host.NotifyAsync(Reference(payment));
        await _host.CancelAsync(_establishment, appointment, _patient);
        await SettleRefundsAsync();

        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"Refunds\"")).ShouldBe(1);
        Status(await GetAsync(Caller.PatientOf(_patient), IdOf(payment))).ShouldBe("refunded");
    }

    [Fact]
    public async Task Given_LateDepositCancellation_When_NotRefundEligible_Then_NoRefund()
    {
        var payment = await SucceededPaymentAsync();

        await _host.CancelAsync(_establishment, payment.GetProperty("appointmentId").GetGuid(), _patient, refundEligible: false);

        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"Refunds\"")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_AccountDeleted_When_Consumed_Then_DirectDataIsRemovedAndTransactionsKept()
    {
        var id = IdOf(await SucceededPaymentAsync());

        await _host.ConsumeAsync(new PatientAccountDeletedIntegrationEvent { PatientId = _patient });

        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"PaymentTransactions\" WHERE \"Id\" = @p0 AND \"PayerPhoneMasked\" IS NULL", id)).ShouldBe(1);
        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"PayableAppointments\"")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_Supervision_When_Reading_Then_FeesAndTransitionsAndEveryDetailReadIsAudited()
    {
        var (_, payment) = await InitiateAsync(phone: "+2250700000002");
        var id = IdOf(payment);
        _host.Clock.Advance(TimeSpan.FromMinutes(31));

        var list = await _host.ReadAsync(Caller.Admin, "/api/v1/admin/payments?alert=pending_too_long&status=pending&olderThanMinutes=30");
        var detail = await _host.ReadAsync(Caller.Admin, $"/api/v1/admin/payments/{id}");

        list.GetProperty("totalCount").GetInt32().ShouldBe(1);
        list.GetProperty("items")[0].TryGetProperty("transitions", out _).ShouldBeFalse();
        detail.GetProperty("providerFeeXof").GetInt32().ShouldBe(0);
        detail.GetProperty("transitions").GetArrayLength().ShouldBe(2);
        (await _host.OutboxCountAsync("payment.admin-action-recorded")).ShouldBe(1);
        (await _host.ScalarAsync<string>("SELECT \"PayloadJson\" FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'payment.admin-action-recorded'"))
            .ShouldContain("view-payment");
        (await CodeAsync(await _host.SendAsync(Caller.Admin, HttpMethod.Get, "/api/v1/admin/payments?alert=nope"))).ShouldBe("payment.invalid_query");
    }
}
