using Healthy.Payment.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing.Containers;
using Npgsql;
using Shouldly;
using static Healthy.Payment.IntegrationTests.Infrastructure.PaymentHost;

namespace Healthy.Payment.IntegrationTests;

/// <summary>Base réelle : RLS croisée par table, journal en ajout seul, index uniques partiels, vues et rôle de supervision.</summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PaymentRlsAndConstraintTests(PostgreSqlFixture postgres) : IAsyncLifetime
{
    private static readonly string[] Tables = ["PaymentTransactions", "PaymentEvents", "Refunds", "PayableAppointments"];

    private PaymentHost _host = null!;
    private readonly Guid _establishmentA = Guid.NewGuid();
    private readonly Guid _establishmentB = Guid.NewGuid();
    private readonly Guid _patientA = Guid.NewGuid();
    private readonly Guid _patientB = Guid.NewGuid();
    private readonly Guid _guardian = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        _host = await PaymentHost.StartAsync(postgres);
        // Le tuteur est responsable du patient A ; chaque établissement a un paiement réussi et un remboursement.
        await _host.ConsumeAsync(new DependentAddedIntegrationEvent
        {
            DependentPatientId = _patientA,
            GuardianPatientId = _guardian,
            Relationship = "parent",
            LegalRepresentative = true,
            GuardianKind = "legal_representative",
            OccurredOn = _host.Clock.UtcNow
        });
        foreach (var (establishment, patient) in new[] { (_establishmentA, _patientA), (_establishmentB, _patientB) })
        {
            var appointment = await _host.RequestPaymentAsync(establishment, patient);
            var payment = await JsonAsync(await _host.PayAsync(patient, appointment));
            _host.Clock.Advance(TimeSpan.FromSeconds(10));
            await _host.NotifyAsync(payment.GetProperty("providerReference").GetString()!);
            await _host.SendAsync(Caller.Billing(establishment), HttpMethod.Post, $"/api/v1/payments/{payment.GetProperty("id").GetGuid()}/refunds",
                new { amountXof = 1_000, reason = "test" });
        }
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private async Task<NpgsqlConnection> OpenAsync(string connectionString, Guid? establishment = null, Guid? patient = null, bool system = false)
    {
        var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT set_config('app.establishment_id', @e, false), set_config('app.patient_id', @p, false), set_config('app.payment_system', @s, false)", connection);
        command.Parameters.AddWithValue("e", establishment?.ToString() ?? string.Empty);
        command.Parameters.AddWithValue("p", patient?.ToString() ?? string.Empty);
        command.Parameters.AddWithValue("s", system ? "on" : string.Empty);
        await command.ExecuteNonQueryAsync();
        return connection;
    }

    private Task<NpgsqlConnection> AppAsync(Guid? establishment = null, Guid? patient = null, bool system = false) =>
        OpenAsync(PostgreSqlFixture.ToAppConnectionString(_host.AdminConnectionString), establishment, patient, system);

    private Task<NpgsqlConnection> SupervisionAsync() => OpenAsync(PostgreSqlFixture.ToPaymentSystemConnectionString(_host.AdminConnectionString));

    private static async Task<List<Guid>> EstablishmentsSeenAsync(NpgsqlConnection connection, string table)
    {
        await using var command = new NpgsqlCommand($"SELECT DISTINCT \"EstablishmentId\" FROM \"{table}\"", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var seen = new List<Guid>();
        while (await reader.ReadAsync())
            seen.Add(reader.GetGuid(0));
        return seen;
    }

    private static async Task<int> ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteNonQueryAsync();
    }

    private static async Task ShouldBeRefusedAsync(NpgsqlConnection connection, string sql, string sqlState) =>
        (await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(connection, sql))).SqlState.ShouldBe(sqlState, sql);

    [Fact]
    public async Task Given_TwoEstablishments_When_ReadingEachTable_Then_EachScopeSeesOnlyItsRows()
    {
        foreach (var table in Tables)
        {
            await using var a = await AppAsync(establishment: _establishmentA);
            await using var b = await AppAsync(establishment: _establishmentB);
            await using var patient = await AppAsync(patient: _patientB);
            await using var guardian = await AppAsync(patient: _guardian);
            await using var none = await AppAsync();

            (await EstablishmentsSeenAsync(a, table)).ShouldBe([_establishmentA], table);
            (await EstablishmentsSeenAsync(b, table)).ShouldBe([_establishmentB], table);
            (await EstablishmentsSeenAsync(patient, table)).ShouldBe([_establishmentB], table);
            (await EstablishmentsSeenAsync(guardian, table)).ShouldBe([_establishmentA], table);
            (await EstablishmentsSeenAsync(none, table)).ShouldBeEmpty(table);
        }
    }

    [Fact]
    public async Task Given_AnotherEstablishment_When_Writing_Then_NoRowIsTouched()
    {
        await using var b = await AppAsync(establishment: _establishmentB);

        foreach (var table in new[] { "PaymentTransactions", "Refunds", "PayableAppointments" })
        {
            (await ExecuteAsync(b, $"UPDATE \"{table}\" SET \"EstablishmentId\" = \"EstablishmentId\" WHERE \"EstablishmentId\" = '{_establishmentA}'")).ShouldBe(0, table);
            // Déplacer sa propre ligne vers l'autre établissement est refusé par WITH CHECK (sauf pour la portée patient, absente ici).
            await ShouldBeRefusedAsync(b, $"UPDATE \"{table}\" SET \"EstablishmentId\" = '{_establishmentA}'", PostgresErrorCodes.InsufficientPrivilege);
        }
    }

    [Fact]
    public async Task Given_TheTransitionLog_When_UpdatingOrDeleting_Then_Refused()
    {
        await using var a = await AppAsync(establishment: _establishmentA);

        await ShouldBeRefusedAsync(a, "UPDATE \"PaymentEvents\" SET \"Source\" = 'event'", PostgresErrorCodes.InsufficientPrivilege);
        await ShouldBeRefusedAsync(a, "DELETE FROM \"PaymentEvents\"", PostgresErrorCodes.InsufficientPrivilege);
        await ShouldBeRefusedAsync(a, "TRUNCATE \"PaymentEvents\"", PostgresErrorCodes.InsufficientPrivilege);
    }

    [Theory]
    [InlineData("initiated")]
    [InlineData("succeeded")]
    public async Task Given_AnAppointment_When_InsertingASecondOpenOrSucceededPayment_Then_TheUniqueIndexRefuses(string status)
    {
        await using var a = await AppAsync(establishment: _establishmentA);
        string Insert(string id) =>
            "INSERT INTO \"PaymentTransactions\" (\"Id\", \"AppointmentId\", \"AppointmentCode\", \"EstablishmentId\", \"PatientId\", \"BookedByPatientId\", \"AmountXof\", "
            + "\"Channel\", \"Status\", \"Provider\", \"ProviderFeeXof\", \"PlatformCommissionXof\", \"RefundedAmountXof\", \"CreatedAt\") "
            + $"SELECT '{id}', \"AppointmentId\", \"AppointmentCode\", \"EstablishmentId\", \"PatientId\", \"BookedByPatientId\", 1, 'card', '{status}', 'simulator', 0, 0, 0, now() "
            + "FROM \"PaymentTransactions\" WHERE \"Status\" = 'succeeded' LIMIT 1";

        if (status == "initiated")
            await ExecuteAsync(a, Insert(Guid.NewGuid().ToString()));

        await ShouldBeRefusedAsync(a, Insert(Guid.NewGuid().ToString()), PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Given_TheSystemScope_When_ReadingAndWriting_Then_AllEstablishmentsAreReadAndNothingIsWritten()
    {
        await using var system = await AppAsync(system: true);

        (await EstablishmentsSeenAsync(system, "PaymentTransactions")).Count.ShouldBe(2);
        (await ExecuteAsync(system, "UPDATE \"PaymentTransactions\" SET \"AmountXof\" = 1")).ShouldBe(0);
        (await ExecuteAsync(system, "DELETE FROM \"PayableAppointments\"")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_TheSupervisionRole_When_Reading_Then_OnlyTheViewColumnsAreReachableAndNothingIsWritable()
    {
        await using var supervision = await SupervisionAsync();

        (await EstablishmentsSeenAsync(supervision, "platform_payments")).Count.ShouldBe(2);
        (await ExecuteAsync(supervision, "SELECT * FROM platform_refunds; SELECT * FROM platform_payment_events")).ShouldBe(-1);
        await ShouldBeRefusedAsync(supervision, "SELECT \"Reason\" FROM \"Refunds\"", PostgresErrorCodes.InsufficientPrivilege);
        await ShouldBeRefusedAsync(supervision, "SELECT \"RedirectUrl\" FROM \"PaymentTransactions\"", PostgresErrorCodes.InsufficientPrivilege);
        await ShouldBeRefusedAsync(supervision, "UPDATE \"PaymentTransactions\" SET \"AmountXof\" = 1", PostgresErrorCodes.InsufficientPrivilege);
        (await _host.ScalarAsync<long>(
            "SELECT count(*) FROM information_schema.columns WHERE table_name LIKE 'platform\\_%' AND column_name IN ('Reason', 'RedirectUrl', 'BookedByPatientId')"))
            .ShouldBe(0);
    }
}
