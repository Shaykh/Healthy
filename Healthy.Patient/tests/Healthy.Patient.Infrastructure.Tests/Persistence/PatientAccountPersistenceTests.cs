using System.Collections;
using System.Data;
using System.Data.Common;
using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Patient.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Infrastructure.Tests.Persistence;

/// <summary>Dépôt du compte patient, liste des suppressions échues et intercepteur RLS, sur la base InMemory (les requêtes SQL propres à PostgreSQL sont couvertes par les tests d'intégration).</summary>
public sealed class PatientAccountPersistenceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

    private readonly PatientDbContext _context;
    private readonly PatientAccountRepository _accounts;
    private readonly PatientSystemAccess _system = new();

    public PatientAccountPersistenceTests()
    {
        var options = new DbContextOptionsBuilder<PatientDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _context = new PatientDbContext(options);
        _context.Database.EnsureCreated();
        _accounts = new PatientAccountRepository(_context, new PatientRepository(_context));
    }

    public void Dispose() => _context.Dispose();

    private async Task<PatientAggregate> AddPatientAsync(string number, string keycloakUserId = "kc-1", string phone = "+2250700000001")
    {
        var patient = PatientAggregate.Register(keycloakUserId, phone, new Healthy.Patient.Domain.Aggregates.PatientDetails("Aya", "Kone", new DateOnly(1990, 1, 1)), number, new DateOnly(2026, 12, 14), Now).Value;
        await _accounts.AddAsync(patient);
        await _context.SaveChangesAsync();
        return patient;
    }

    [Fact]
    public async Task Given_Patients_When_Finding_Then_ByIdAndByKeycloakUser()
    {
        var patient = await AddPatientAsync("PAT-2026-00001");

        (await _accounts.FindAsync(patient.Id))!.Id.ShouldBe(patient.Id);
        (await _accounts.FindByKeycloakUserIdAsync("kc-1"))!.Id.ShouldBe(patient.Id);
        (await _accounts.FindByKeycloakUserIdAsync("other")).ShouldBeNull();
    }

    [Fact]
    public async Task Given_ExistingNumbers_When_AllocatingNext_Then_FormatIsPrefixedAndPadded()
    {
        await AddPatientAsync("PAT-2026-00001");

        (await _accounts.NextPatientNumberAsync(2026)).ShouldBe("PAT-2026-00002");
    }

    [Fact]
    public async Task Given_Coverages_When_Replacing_Then_OldOnesAreRemovedAndSorted()
    {
        var patient = await AddPatientAsync("PAT-2026-00001");
        var old = Coverage.Create(patient.Id, "cmu", "111", null, null).Value;
        await _context.Coverages.AddAsync(old);
        await _context.SaveChangesAsync();

        await _accounts.ReplaceCoveragesAsync(patient.Id, [Coverage.Create(patient.Id, "cmu", "222", null, null).Value, Coverage.Create(patient.Id, "cmu", "100", null, null).Value]);
        await _context.SaveChangesAsync();

        (await _accounts.GetCoveragesAsync(patient.Id)).Select(c => c.Number).ShouldBe(["100", "222"]);
    }

    [Fact]
    public async Task Given_Dependencies_When_Querying_Then_BothDirectionsAndRemoval()
    {
        var guardian = await AddPatientAsync("PAT-2026-00001");
        var child = await AddPatientAsync("PAT-2026-00002", "kc-2", "+2250700000002");
        var dependency = Dependency.Create(guardian.Id, child.Id, "child", true, Now).Value;
        await _accounts.AddDependencyAsync(dependency);
        await _context.SaveChangesAsync();

        (await _accounts.GetDependenciesOfGuardianAsync(guardian.Id)).ShouldHaveSingleItem();
        (await _accounts.GetGuardiansOfAsync(child.Id)).ShouldHaveSingleItem();
        (await _accounts.FindDependencyAsync(guardian.Id, child.Id)).ShouldNotBeNull();
        (await _accounts.IsSoleLegalRepresentativeOfAnyDependentAsync(guardian.Id)).ShouldBeTrue();

        var second = await AddPatientAsync("PAT-2026-00003", "kc-3", "+2250700000003");
        await _accounts.AddDependencyAsync(Dependency.Create(second.Id, child.Id, "child", true, Now).Value);
        await _context.SaveChangesAsync();
        // Avec un autre représentant légal, le dépôt interroge la fonction SQL patient_is_co_guardian_pending_deletion (REV-13-007), que la base InMemory ne connaît pas : le résultat « faux » est
        // couvert sur PostgreSQL par AccountsApiTests (demande de suppression admise puis refusée selon le statut de l'autre représentant légal).
        (await _accounts.GetGuardiansOfAsync(child.Id)).Count(g => g.LegalRepresentative).ShouldBe(2);

        _accounts.RemoveDependency(dependency);
        await _context.SaveChangesAsync();
        (await _accounts.FindDependencyAsync(guardian.Id, child.Id)).ShouldBeNull();
    }

    [Fact]
    public async Task Given_DeletionRequests_When_Finding_Then_OpenAndExecutedAreDistinguished()
    {
        var patient = await AddPatientAsync("PAT-2026-00001");
        var open = DeletionRequest.Open(patient.Id, "kc-1", Now);
        await _accounts.AddDeletionRequestAsync(open);
        await _context.SaveChangesAsync();

        (await _accounts.FindOpenDeletionRequestAsync(patient.Id))!.Id.ShouldBe(open.Id);
        (await _accounts.FindExecutedDeletionRequestAsync(patient.Id)).ShouldBeNull();

        open.MarkExecuted(Now);
        await _context.SaveChangesAsync();
        (await _accounts.FindOpenDeletionRequestAsync(patient.Id)).ShouldBeNull();
        (await _accounts.FindExecutedDeletionRequestAsync(patient.Id))!.Id.ShouldBe(open.Id);
    }

    [Fact]
    public async Task Given_PendingDeletions_When_ListingDue_Then_OnlyDueOnesInOrderAndBounded()
    {
        var due1 = await AddPatientAsync("PAT-2026-00001");
        var due2 = await AddPatientAsync("PAT-2026-00002", "kc-2", "+2250700000002");
        var notDue = await AddPatientAsync("PAT-2026-00003", "kc-3", "+2250700000003");
        await AddPatientAsync("PAT-2026-00004", "kc-4", "+2250700000004");
        due1.RequestDeletion(Now.AddDays(-40));
        due2.RequestDeletion(Now.AddDays(-35));
        notDue.RequestDeletion(Now);
        await _context.SaveChangesAsync();

        var listed = await new DueAccountDeletions(_context, _system).ListDueAsync(Now, 10);
        var bounded = await new DueAccountDeletions(_context, _system).ListDueAsync(Now, 1);

        listed.ShouldBe([due1.Id, due2.Id]);
        bounded.ShouldBe([due1.Id]);
        _system.IsActive.ShouldBeFalse();
    }

    [Theory]
    [InlineData(true, "kc-sub", true, "kc-sub", "on")]
    [InlineData(false, "kc-sub", false, "", "")]
    public async Task Given_ConnectionOpened_When_Intercepting_Then_SessionVariablesAreSet(bool authenticated, string subject, bool systemActive, string expectedSubject, string expectedSystem)
    {
        _ = systemActive;
        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.IsAuthenticated).Returns(authenticated);
        user.SetupGet(u => u.Subject).Returns(subject);
        var system = new PatientSystemAccess();
        var interceptor = new PatientAccountRlsInterceptor(user.Object, system);

        using (expectedSystem == "on" ? system.Begin(PatientSystemReason.AccountDeletionTask) : new NoopScope())
        {
            var syncConnection = new FakeConnection();
            interceptor.ConnectionOpened(syncConnection, null!);
            syncConnection.Command.Parameters["@keycloak_user_id"].ShouldBe(expectedSubject);
            syncConnection.Command.Parameters["@patient_system"].ShouldBe(expectedSystem);
            syncConnection.Command.CommandText.ShouldContain("app.patient_system");

            var asyncConnection = new FakeConnection();
            await interceptor.ConnectionOpenedAsync(asyncConnection, null!);
            asyncConnection.Command.Executed.ShouldBeTrue();
        }
    }

    private sealed class NoopScope : IDisposable
    {
        public void Dispose()
        {
        }
    }

    private sealed class FakeConnection : DbConnection
    {
        public FakeCommand Command { get; } = new();

        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;
        public override string Database => "fake";
        public override string DataSource => "fake";
        public override string ServerVersion => "1";
        public override ConnectionState State => ConnectionState.Open;
        public override void ChangeDatabase(string databaseName) { }
        public override void Close() { }
        public override void Open() { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => Command;
    }

    private sealed class FakeCommand : DbCommand
    {
        private readonly FakeParameters _parameters = new();

        public bool Executed { get; private set; }
        public Dictionary<string, object?> Parameters => _parameters.Values;

        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; }
        protected override DbParameterCollection DbParameterCollection => _parameters;
        protected override DbTransaction? DbTransaction { get; set; }
        public override void Cancel() { }
        public override int ExecuteNonQuery() { Executed = true; return 0; }
        public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken) { Executed = true; return Task.FromResult(0); }
        public override object? ExecuteScalar() => null;
        public override void Prepare() { }
        protected override DbParameter CreateDbParameter() => new FakeParameter();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
    }

    private sealed class FakeParameter : DbParameter
    {
        public override DbType DbType { get; set; }
        public override ParameterDirection Direction { get; set; }
        public override bool IsNullable { get; set; }
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string ParameterName { get; set; } = string.Empty;
        public override int Size { get; set; }
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string SourceColumn { get; set; } = string.Empty;
        public override bool SourceColumnNullMapping { get; set; }
        public override object? Value { get; set; }
        public override void ResetDbType() { }
    }

    private sealed class FakeParameters : DbParameterCollection
    {
        private readonly List<DbParameter> _items = [];

        public Dictionary<string, object?> Values => _items.ToDictionary(p => p.ParameterName, p => p.Value);
        public override int Count => _items.Count;
        public override object SyncRoot => this;
        public override int Add(object value) { _items.Add((DbParameter)value); return _items.Count - 1; }
        public override void AddRange(Array values) { foreach (var value in values) Add(value); }
        public override void Clear() => _items.Clear();
        public override bool Contains(object value) => _items.Contains((DbParameter)value);
        public override bool Contains(string value) => _items.Any(p => p.ParameterName == value);
        public override void CopyTo(Array array, int index) => throw new NotSupportedException();
        public override IEnumerator GetEnumerator() => _items.GetEnumerator();
        public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
        public override int IndexOf(string parameterName) => _items.FindIndex(p => p.ParameterName == parameterName);
        public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
        public override void Remove(object value) => _items.Remove((DbParameter)value);
        public override void RemoveAt(int index) => _items.RemoveAt(index);
        public override void RemoveAt(string parameterName) => _items.RemoveAt(IndexOf(parameterName));
        protected override DbParameter GetParameter(int index) => _items[index];
        protected override DbParameter GetParameter(string parameterName) => _items[IndexOf(parameterName)];
        protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
        protected override void SetParameter(string parameterName, DbParameter value) => _items[IndexOf(parameterName)] = value;
    }
}
