using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Registration for the outbox processor and its failure-policy options.
/// </summary>
public static class OutboxProcessorServiceCollectionExtensions
{
    /// <summary>
    /// Registers the outbox processor hosted service and binds <see cref="OutboxProcessorOptions"/> from the "OutboxProcessor" config section.
    /// Call after registering <see cref="IOutboxStore"/> and <see cref="IMessagePublisher"/>.
    /// </summary>
    public static IServiceCollection AddOutboxProcessor(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OutboxProcessorOptions>(configuration.GetSection("OutboxProcessor"));
        services.AddHostedService<OutboxProcessorHostedService>();
        return services;
    }
}
