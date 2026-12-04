using System.Data;
using System.Data.Common;
using Healthy.Shared.Infrastructure.Establishments;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Establishments;

public sealed class EstablishmentRlsConnectionInterceptorTests
{
    private static readonly Guid EstablishmentA = Guid.NewGuid();
    private static readonly Guid Patient = Guid.NewGuid();

    [Fact]
    public void Given_Context_When_ConnectionOpened_Then_SetsBothSessionVariablesWithSetConfig()
    {
        var context = new EstablishmentContext();
        var connection = new RecordingConnection();
        var sut = new EstablishmentRlsConnectionInterceptor(context);

        using (context.Use(EstablishmentA, Patient))
            sut.ConnectionOpened(connection, null!);

        var command = connection.Commands.ShouldHaveSingleItem();
        command.CommandText.ShouldContain("set_config('app.establishment_id', @establishment_id, false)");
        command.CommandText.ShouldContain("set_config('app.patient_id', @patient_id, false)");
        command.ExecutedSynchronously.ShouldBeTrue();
        command.Values["@establishment_id"].ShouldBe(EstablishmentA.ToString());
        command.Values["@patient_id"].ShouldBe(Patient.ToString());
    }

    [Fact]
    public async Task Given_Context_When_ConnectionOpenedAsync_Then_SetsBothSessionVariablesAsynchronously()
    {
        var context = new EstablishmentContext();
        var connection = new RecordingConnection();
        var sut = new EstablishmentRlsConnectionInterceptor(context);

        using (context.Use(EstablishmentA))
            await sut.ConnectionOpenedAsync(connection, null!);

        var command = connection.Commands.ShouldHaveSingleItem();
        command.ExecutedAsynchronously.ShouldBeTrue();
        command.Values["@establishment_id"].ShouldBe(EstablishmentA.ToString());
        command.Values["@patient_id"].ShouldBe(string.Empty);
    }

    [Fact]
    public void Given_NoContext_When_ConnectionOpened_Then_SetsEmptyStringsToResetPooledConnection()
    {
        var connection = new RecordingConnection();
        var sut = new EstablishmentRlsConnectionInterceptor(new EstablishmentContext());

        sut.ConnectionOpened(connection, null!);

        var command = connection.Commands.ShouldHaveSingleItem();
        command.Values["@establishment_id"].ShouldBe(string.Empty);
        command.Values["@patient_id"].ShouldBe(string.Empty);
    }

    [Fact]
    public async Task Given_NoContext_When_ConnectionOpenedAsync_Then_SetsEmptyStrings()
    {
        var connection = new RecordingConnection();
        var sut = new EstablishmentRlsConnectionInterceptor(new EstablishmentContext());

        await sut.ConnectionOpenedAsync(connection, null!);

        var command = connection.Commands.ShouldHaveSingleItem();
        command.Values["@establishment_id"].ShouldBe(string.Empty);
        command.Values["@patient_id"].ShouldBe(string.Empty);
    }

    [Fact]
    public void Given_ContextChangedBetweenOpenings_When_ConnectionOpened_Then_EachOpeningReadsTheCurrentContext()
    {
        var context = new EstablishmentContext();
        var sut = new EstablishmentRlsConnectionInterceptor(context);
        var first = new RecordingConnection();
        var second = new RecordingConnection();

        using (context.Use(EstablishmentA))
            sut.ConnectionOpened(first, null!);
        sut.ConnectionOpened(second, null!);

        first.Commands.Single().Values["@establishment_id"].ShouldBe(EstablishmentA.ToString());
        second.Commands.Single().Values["@establishment_id"].ShouldBe(string.Empty);
    }

    private sealed class RecordingConnection : DbConnection
    {
        public List<RecordingCommand> Commands { get; } = [];

        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;

        public override string Database => "test";

        public override string DataSource => "test";

        public override string ServerVersion => "0";

        public override ConnectionState State => ConnectionState.Open;

        public override void ChangeDatabase(string databaseName)
        {
        }

        public override void Close()
        {
        }

        public override void Open()
        {
        }

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();

        protected override DbCommand CreateDbCommand()
        {
            var command = new RecordingCommand(this);
            Commands.Add(command);
            return command;
        }
    }

    private sealed class RecordingCommand(DbConnection connection) : DbCommand
    {
        private readonly RecordingParameterCollection _parameters = new();

        public bool ExecutedSynchronously { get; private set; }

        public bool ExecutedAsynchronously { get; private set; }

        public Dictionary<string, string> Values =>
            _parameters.Items.ToDictionary(p => p.ParameterName, p => (string)p.Value!);

        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string CommandText { get; set; } = string.Empty;

        public override int CommandTimeout { get; set; }

        public override CommandType CommandType { get; set; }

        public override bool DesignTimeVisible { get; set; }

        public override UpdateRowSource UpdatedRowSource { get; set; }

        protected override DbConnection? DbConnection { get; set; } = connection;

        protected override DbParameterCollection DbParameterCollection => _parameters;

        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel()
        {
        }

        public override int ExecuteNonQuery()
        {
            ExecutedSynchronously = true;
            return 0;
        }

        public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
        {
            ExecutedAsynchronously = true;
            return Task.FromResult(0);
        }

        public override object? ExecuteScalar() => null;

        public override void Prepare()
        {
        }

        protected override DbParameter CreateDbParameter() => new RecordingParameter();

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
    }

    private sealed class RecordingParameter : DbParameter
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

        public override void ResetDbType()
        {
        }
    }

    private sealed class RecordingParameterCollection : DbParameterCollection
    {
        public List<DbParameter> Items { get; } = [];

        public override int Count => Items.Count;

        public override object SyncRoot => Items;

        public override int Add(object value)
        {
            Items.Add((DbParameter)value);
            return Items.Count - 1;
        }

        public override void AddRange(Array values)
        {
            foreach (var value in values)
                Add(value);
        }

        public override void Clear() => Items.Clear();

        public override bool Contains(object value) => Items.Contains((DbParameter)value);

        public override bool Contains(string value) => Items.Any(p => p.ParameterName == value);

        public override void CopyTo(Array array, int index) => ((System.Collections.ICollection)Items).CopyTo(array, index);

        public override System.Collections.IEnumerator GetEnumerator() => Items.GetEnumerator();

        public override int IndexOf(object value) => Items.IndexOf((DbParameter)value);

        public override int IndexOf(string parameterName) => Items.FindIndex(p => p.ParameterName == parameterName);

        public override void Insert(int index, object value) => Items.Insert(index, (DbParameter)value);

        public override void Remove(object value) => Items.Remove((DbParameter)value);

        public override void RemoveAt(int index) => Items.RemoveAt(index);

        public override void RemoveAt(string parameterName) => Items.RemoveAt(IndexOf(parameterName));

        protected override DbParameter GetParameter(int index) => Items[index];

        protected override DbParameter GetParameter(string parameterName) => Items[IndexOf(parameterName)];

        protected override void SetParameter(int index, DbParameter value) => Items[index] = value;

        protected override void SetParameter(string parameterName, DbParameter value) => Items[IndexOf(parameterName)] = value;
    }
}
