using System.Reflection;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;

/// <summary>
/// Une « instance de service » producteur pour les tests d'outbox : son propre conteneur de services (DbContext, magasin d'outbox,
/// producteur RabbitMQ connecté au courtier de test) et son propre <see cref="OutboxProcessorHostedService"/>, sur une base partagée.
/// Deux instances créées sur la même base reproduisent deux réplicas d'un même service.
/// </summary>
public sealed class OutboxProcessorInstance : IAsyncDisposable
{
    private readonly ServiceProvider _provider;
    private readonly RabbitMQMessagePublisher _publisher;
    private readonly OutboxProcessorHostedService _processor;

    private OutboxProcessorInstance(ServiceProvider provider, RabbitMQMessagePublisher publisher, OutboxProcessorHostedService processor)
    {
        _provider = provider;
        _publisher = publisher;
        _processor = processor;
    }

    /// <summary>Crée l'instance (la connexion RabbitMQ est établie paresseusement par le producteur, à la première publication).</summary>
    /// <param name="postgresConnectionString">Base PostgreSQL contenant l'outbox.</param>
    /// <param name="configuration">Configuration RabbitMQ (voir <c>MessagingTestNames.ToConfiguration</c>).</param>
    /// <param name="options">Options du processeur d'outbox.</param>
    /// <param name="storeHook">Point d'interception optionnel des appels au magasin d'outbox.</param>
    /// <param name="publisherHook">Point d'interception optionnel des appels au producteur.</param>
    public static OutboxProcessorInstance Create(
        string postgresConnectionString,
        IConfiguration configuration,
        OutboxProcessorOptions options,
        Func<MethodInfo, object?[], Task>? storeHook = null,
        Func<MethodInfo, object?[], Task>? publisherHook = null)
    {
        var publisher = new RabbitMQMessagePublisher(configuration, NullLogger<RabbitMQMessagePublisher>.Instance);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<TestMessagingDbContext>(o => o.UseNpgsql(postgresConnectionString));
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<TestMessagingDbContext>());
        services.AddScoped<IOutboxStore>(sp =>
        {
            var store = new EfCoreOutboxStore(sp.GetRequiredService<IHasOutbox>());
            return storeHook is null ? store : InterceptingProxy.Create<IOutboxStore>(store, storeHook);
        });
        services.AddSingleton<IMessagePublisher>(_ =>
            publisherHook is null ? publisher : InterceptingProxy.Create<IMessagePublisher>(publisher, publisherHook));

        var provider = services.BuildServiceProvider();
        var processor = new OutboxProcessorHostedService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(options),
            NullLogger<OutboxProcessorHostedService>.Instance);
        return new OutboxProcessorInstance(provider, publisher, processor);
    }

    /// <summary>Démarre le processeur (boucle de fond).</summary>
    public Task StartAsync() => ((IHostedService)_processor).StartAsync(CancellationToken.None);

    /// <summary>Arrête le processeur.</summary>
    public Task StopAsync() => ((IHostedService)_processor).StopAsync(CancellationToken.None);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        try
        {
            await StopAsync();
        }
        finally
        {
            _processor.Dispose();
            await _publisher.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }
}
