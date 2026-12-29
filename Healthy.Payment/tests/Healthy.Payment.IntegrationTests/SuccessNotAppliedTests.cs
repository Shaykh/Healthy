using System.Net;
using System.Text.Json;
using Healthy.Payment.Infrastructure.Persistence;
using Healthy.Payment.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Shouldly;
using static Healthy.Payment.IntegrationTests.Infrastructure.PaymentHost;

namespace Healthy.Payment.IntegrationTests;

/// <summary>Alerte <c>success_not_applied</c> d'un paiement réussi jamais confirmé par le rendez-vous (REV-17-002), et reprise de la migration.</summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class SuccessNotAppliedTests(PostgreSqlFixture postgres) : IAsyncLifetime
{
    private PaymentHost _host = null!;
    private readonly Guid _establishment = Guid.NewGuid();
    private readonly Guid _patient = Guid.NewGuid();

    public async Task InitializeAsync() => _host = await PaymentHost.StartAsync(postgres);

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private async Task<(Guid Appointment, Guid Payment)> SucceedAsync()
    {
        var appointment = await _host.RequestPaymentAsync(_establishment, _patient);
        var response = await _host.PayAsync(_patient, appointment);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var payment = await JsonAsync(response);
        _host.Clock.Advance(TimeSpan.FromSeconds(10));
        (await _host.NotifyAsync(payment.GetProperty("providerReference").GetString()!)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return (appointment, payment.GetProperty("id").GetGuid());
    }

    private async Task<List<string>> AlertsOfAsync(Guid payment) =>
        (await _host.ReadAsync(Caller.Admin, $"/api/v1/admin/payments/{payment}")).GetProperty("alerts").EnumerateArray().Select(a => a.GetString()!).ToList();

    private async Task<int> CountAsync() =>
        (await _host.ReadAsync(Caller.Admin, "/api/v1/admin/payments?alert=success_not_applied")).GetProperty("totalCount").GetInt32();

    [Fact]
    public async Task Given_ASuccessNeverConfirmed_When_Supervising_Then_FlaggedOnlyAfterFifteenMinutes()
    {
        var (_, payment) = await SucceedAsync();
        _host.Clock.Advance(TimeSpan.FromMinutes(15) - TimeSpan.FromSeconds(1));
        (await AlertsOfAsync(payment)).ShouldBeEmpty();
        (await CountAsync()).ShouldBe(0);

        _host.Clock.Advance(TimeSpan.FromSeconds(2));

        (await AlertsOfAsync(payment)).ShouldBe(["success_not_applied"]);
        (await CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Given_AConfirmationReceivedTwice_When_Supervising_Then_NoAlertAndTheFirstDateIsKept()
    {
        var (appointment, payment) = await SucceedAsync();

        await _host.BookedAsync(_establishment, appointment, _patient);
        var first = await _host.ScalarAsync<DateTime>("SELECT \"AppliedAt\" FROM \"PaymentTransactions\" WHERE \"Id\" = @p0", payment);
        _host.Clock.Advance(TimeSpan.FromHours(1));
        await _host.BookedAsync(_establishment, appointment, _patient);

        (await _host.ScalarAsync<DateTime>("SELECT \"AppliedAt\" FROM \"PaymentTransactions\" WHERE \"Id\" = @p0", payment)).ShouldBe(first);
        (await AlertsOfAsync(payment)).ShouldBeEmpty();
        (await CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Given_ALateCancellationKeepingTheDeposit_When_Supervising_Then_NoAlert()
    {
        var (appointment, payment) = await SucceedAsync();
        await _host.BookedAsync(_establishment, appointment, _patient);

        await _host.CancelAsync(_establishment, appointment, _patient, refundEligible: false);
        _host.Clock.Advance(TimeSpan.FromHours(1));

        (await AlertsOfAsync(payment)).ShouldBeEmpty();
        (await CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Given_ABookingOfAnotherEstablishment_When_Consumed_Then_RefusedAndNothingIsWritten()
    {
        var (appointment, payment) = await SucceedAsync();

        await Should.ThrowAsync<InvalidOperationException>(() => _host.BookedAsync(Guid.NewGuid(), appointment, _patient));

        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"PaymentTransactions\" WHERE \"Id\" = @p0 AND \"AppliedAt\" IS NULL", payment)).ShouldBe(1);
    }

    [Fact]
    public async Task Given_PaymentsBeforeTheMigration_When_Migrating_Then_OnlyAppliedSuccessesAreBackfilledAndSupervisionStillReads()
    {
        var (_, succeeded) = await SucceedAsync();
        var (_, unapplied) = await SucceedAsync();
        await _host.ScalarAsync<long>(
            "WITH changed AS (UPDATE \"PaymentTransactions\" SET \"UnappliedAt\" = now() WHERE \"Id\" = @p0 RETURNING 1) SELECT count(*) FROM changed", unapplied);

        await using (var context = new PaymentDbContext(
            new DbContextOptionsBuilder<PaymentDbContext>()
                .UseNpgsql(PostgreSqlFixture.ToMigratorConnectionString(_host.AdminConnectionString))
                .Options))
        {
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync("InitialCreate");
            await migrator.MigrateAsync();
        }

        NpgsqlConnection.ClearAllPools();
        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"PaymentTransactions\" WHERE \"Id\" = @p0 AND \"AppliedAt\" = \"CompletedAt\"", succeeded)).ShouldBe(1);
        (await _host.ScalarAsync<long>("SELECT count(*) FROM \"PaymentTransactions\" WHERE \"Id\" = @p0 AND \"AppliedAt\" IS NULL", unapplied)).ShouldBe(1);
        (await _host.ScalarAsync<bool>("SELECT relforcerowsecurity FROM pg_class WHERE relname = 'PaymentTransactions'")).ShouldBeTrue();
        _host.Clock.Advance(TimeSpan.FromHours(1));
        (await AlertsOfAsync(succeeded)).ShouldBeEmpty();
        (await AlertsOfAsync(unapplied)).ShouldBe(["success_not_applied"]);
    }
}
