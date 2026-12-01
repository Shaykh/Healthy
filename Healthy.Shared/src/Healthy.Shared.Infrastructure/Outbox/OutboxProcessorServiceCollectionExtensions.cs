using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Enregistrement du processeur d'outbox et de ses options de politique d'échec.
/// </summary>
public static class OutboxProcessorServiceCollectionExtensions
{
    /// <summary>
    /// Enregistre le service hébergé du processeur d'outbox et lie <see cref="OutboxProcessorOptions"/> à la section de configuration <c>OutboxProcessor</c>.
    /// À appeler après l'enregistrement de <see cref="IOutboxStore"/> et de <c>IMessagePublisher</c>.
    /// </summary>
    public static IServiceCollection AddOutboxProcessor(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OutboxProcessorOptions>(configuration.GetSection("OutboxProcessor"));
        services.AddHostedService<OutboxProcessorHostedService>();
        return services;
    }
}
