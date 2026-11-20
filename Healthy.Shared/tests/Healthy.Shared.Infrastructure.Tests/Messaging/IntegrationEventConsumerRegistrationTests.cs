using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

/// <summary>
/// D7 : le magasin d'idempotence durable est enregistré par défaut ; son absence fait échouer le démarrage ;
/// le magasin en mémoire n'est utilisé que sur demande explicite.
/// </summary>
public sealed class IntegrationEventConsumerRegistrationTests
{
    private sealed class FakeStoreDbContext(DbContextOptions<FakeStoreDbContext> options) : DbContext(options), IProcessedMessageStoreDbContext
    {
        public DbSet<ProcessedIntegrationMessage> ProcessedIntegrationMessages => Set<ProcessedIntegrationMessage>();
    }

    private static Type? RegisteredStoreType(IServiceCollection services) =>
        services.Single(d => d.ServiceType == typeof(IProcessedMessageStore)).ImplementationType;

    private static void AddSubscription(IntegrationEventConsumerBuilder builder) =>
        builder.AddSubscription<PatientCreatedIntegrationEvent>("q", "patient.created");

    [Fact]
    public void Given_StoreDbContextRegistered_When_AddingConsumer_Then_DurableStoreAndPurgeAreRegistered()
    {
        var services = new ServiceCollection();
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<FakeStoreDbContext>());

        services.AddIntegrationEventConsumer(AddSubscription);

        RegisteredStoreType(services).ShouldBe(typeof(ProcessedMessageStoreEfCore));
        services.ShouldContain(d => d.ImplementationType == typeof(ProcessedMessagePurgeHostedService));
    }

    [Fact]
    public void Given_NoStoreDbContext_When_AddingConsumer_Then_ThrowsInvalidOperationException()
    {
        var services = new ServiceCollection();

        var exception = Should.Throw<InvalidOperationException>(() => services.AddIntegrationEventConsumer(AddSubscription));

        exception.Message.ShouldContain("IProcessedMessageStoreDbContext");
    }

    [Fact]
    public void Given_ExplicitInMemoryStore_When_AddingConsumer_Then_InMemoryStoreIsRegisteredWithoutPurge()
    {
        var services = new ServiceCollection();

        services.AddIntegrationEventConsumer(b =>
        {
            AddSubscription(b);
            b.WithProcessedMessageStore<ProcessedMessageStoreInMemory>();
        });

        RegisteredStoreType(services).ShouldBe(typeof(ProcessedMessageStoreInMemory));
        services.ShouldNotContain(d => d.ImplementationType == typeof(ProcessedMessagePurgeHostedService));
    }

    [Fact]
    public void Given_ExplicitDurableStoreWithoutDbContextRegistration_When_AddingConsumer_Then_DoesNotThrow()
    {
        // Demande explicite : le choix appartient à l'appelant (le contexte peut être enregistré par une autre voie).
        var services = new ServiceCollection();

        Should.NotThrow(() => services.AddIntegrationEventConsumer(b =>
        {
            AddSubscription(b);
            b.WithProcessedMessageStore<ProcessedMessageStoreEfCore>();
        }));

        RegisteredStoreType(services).ShouldBe(typeof(ProcessedMessageStoreEfCore));
    }

    [Fact]
    public void Given_IdempotencyDisabledAndNoStoreDbContext_When_AddingConsumer_Then_DoesNotThrow()
    {
        var services = new ServiceCollection();

        Should.NotThrow(() => services.AddIntegrationEventConsumer(b =>
        {
            AddSubscription(b);
            b.WithIdempotency(false);
        }));
    }

    [Fact]
    public void Given_DefaultOptions_When_Reading_Then_ClaimFiveMinutesProcessedSevenDaysPurgeHourly()
    {
        var options = new ProcessedMessageOptions();

        options.ClaimTtl.ShouldBe(TimeSpan.FromMinutes(5));
        options.ProcessedTtl.ShouldBe(TimeSpan.FromDays(7));
        options.PurgeInterval.ShouldBe(TimeSpan.FromMinutes(60));
    }

    [Theory]
    [InlineData(0, 7, 60)]
    [InlineData(5, 0, 60)]
    [InlineData(5, 7, -1)]
    public void Given_NonPositiveDuration_When_Validating_Then_Throws(int claimMinutes, int processedDays, int purgeMinutes)
    {
        var options = new ProcessedMessageOptions { ClaimTtlMinutes = claimMinutes, ProcessedTtlDays = processedDays, PurgeIntervalMinutes = purgeMinutes };

        Should.Throw<InvalidOperationException>(() => options.Validate()).Message.ShouldContain("ProcessedMessages:");
    }
}
