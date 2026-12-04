using System.Text.Json;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.IntegrationEvents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Outbox;

/// <summary>Enveloppe v2 (D7, CT-09-008) : enrichissement par la méthode typée de l'outbox.</summary>
public sealed class EfCoreOutboxWriterTests
{
    [EventClassification(DataClassification.Health)]
    private sealed record SampleHealthEvent : IntegrationEvent
    {
        public Guid PatientId { get; init; }
    }

    private sealed record UnclassifiedEvent : IntegrationEvent;

    private sealed class OutboxDbContext(DbContextOptions<OutboxDbContext> options) : DbContext(options), IHasOutbox
    {
        public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    }

    private sealed class EstablishmentContextStub(Guid? id) : IEstablishmentContext
    {
        public Guid? EstablishmentId { get; } = id;
        public Guid? PatientId => null;
    }

    private static OutboxDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<OutboxDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static IConfiguration Configuration(string? producer = "Patient") =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(producer is null ? [] : new Dictionary<string, string?> { ["Messaging:Producer"] = producer })
            .Build();

    private static ICorrelationIdAccessor Correlation(string? id)
    {
        var accessor = new Mock<ICorrelationIdAccessor>();
        accessor.Setup(a => a.GetCorrelationId()).Returns(id);
        return accessor.Object;
    }

    private static async Task<JsonElement> EnqueueAsync(SampleHealthEvent integrationEvent, IConfiguration configuration, string? correlationId, Guid? establishmentId)
    {
        await using var context = CreateContext();
        var writer = new EfCoreOutboxWriter(context, configuration, Correlation(correlationId), new EstablishmentContextStub(establishmentId));

        await writer.EnqueueAsync("patient.sample", integrationEvent);

        var row = context.OutboxMessages.Local.Single();
        row.RoutingKey.ShouldBe("patient.sample");
        row.EventTypeName.ShouldBe(typeof(SampleHealthEvent).FullName);
        return JsonSerializer.Deserialize<JsonElement>(row.PayloadJson);
    }

    [Fact]
    public async Task Given_TypedEvent_When_Enqueued_Then_PayloadCarriesTheV2Envelope()
    {
        var establishment = Guid.NewGuid();
        var patientId = Guid.NewGuid();

        var payload = await EnqueueAsync(new SampleHealthEvent { PatientId = patientId }, Configuration("Patient"), "corr-1", establishment);

        payload.GetProperty("eventVersion").GetInt32().ShouldBe(1);
        payload.GetProperty("producer").GetString().ShouldBe("Patient");
        payload.GetProperty("correlationId").GetString().ShouldBe("corr-1");
        payload.GetProperty("establishmentId").GetGuid().ShouldBe(establishment);
        payload.GetProperty("dataClassification").GetString().ShouldBe("health");
        payload.GetProperty("patientId").GetGuid().ShouldBe(patientId);
        payload.GetProperty("eventId").GetGuid().ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task Given_NoEstablishmentAnywhere_When_Enqueued_Then_EstablishmentIdAndCorrelationIdAreNull()
    {
        var payload = await EnqueueAsync(new SampleHealthEvent(), Configuration(), correlationId: null, establishmentId: null);

        payload.GetProperty("establishmentId").ValueKind.ShouldBe(JsonValueKind.Null);
        payload.GetProperty("correlationId").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Given_EstablishmentAlreadySetOnTheEvent_When_Enqueued_Then_ItIsKeptOverTheContext()
    {
        var own = Guid.NewGuid();

        var payload = await EnqueueAsync(new SampleHealthEvent { EstablishmentId = own }, Configuration(), "c", Guid.NewGuid());

        payload.GetProperty("establishmentId").GetGuid().ShouldBe(own);
    }

    [Fact]
    public async Task Given_ProducerAlreadySetOnTheEvent_When_Enqueued_Then_ItIsKept()
    {
        var payload = await EnqueueAsync(new SampleHealthEvent { Producer = "Other" }, Configuration("Patient"), "c", null);

        payload.GetProperty("producer").GetString().ShouldBe("Other");
    }

    [Fact]
    public async Task Given_NoConfiguredProducer_When_Enqueued_Then_ProducerIsDerivedFromTheEntryAssembly()
    {
        var payload = await EnqueueAsync(new SampleHealthEvent(), Configuration(producer: null), "c", null);

        var expected = EfCoreOutboxWriter.DefaultProducerName(System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name);
        payload.GetProperty("producer").GetString().ShouldBe(expected);
        expected.ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("Healthy.Patient.Api", "Patient")]
    [InlineData("Healthy.MedicalRecords.Api", "MedicalRecords")]
    [InlineData("Healthy.Gateway", "Gateway")]
    [InlineData("Billing", "Billing")]
    [InlineData(null, "Unknown")]
    [InlineData("", "Unknown")]
    public void Given_EntryAssemblyName_When_ResolvingDefaultProducer_Then_PrefixAndApiSuffixAreRemoved(string? assemblyName, string expected)
    {
        EfCoreOutboxWriter.DefaultProducerName(assemblyName).ShouldBe(expected);
    }

    [Fact]
    public async Task Given_EventWithoutClassificationAttribute_When_Enqueued_Then_Throws()
    {
        await using var context = CreateContext();
        var writer = new EfCoreOutboxWriter(context, Configuration(), Correlation(null), new EstablishmentContextStub(null));

        var act = () => writer.EnqueueAsync("x.y", new UnclassifiedEvent());

        var ex = await Should.ThrowAsync<InvalidOperationException>(act);
        ex.Message.ShouldContain(nameof(UnclassifiedEvent));
        context.OutboxMessages.Local.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_StringVariant_When_Enqueued_Then_RowIsWrittenAsIs()
    {
        await using var context = CreateContext();
        var writer = new EfCoreOutboxWriter(context, Configuration(), Correlation("c"), new EstablishmentContextStub(null));

        await writer.EnqueueAsync("a.b", "Some.Type", "{\"x\":1}");

        var row = context.OutboxMessages.Local.Single();
        row.EventTypeName.ShouldBe("Some.Type");
        row.PayloadJson.ShouldBe("{\"x\":1}");
    }
}
