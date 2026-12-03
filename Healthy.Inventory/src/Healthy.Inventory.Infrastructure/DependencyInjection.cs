using Healthy.Inventory.Domain.Repositories;
using Healthy.Inventory.Infrastructure.Persistence;
using Healthy.Inventory.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Resilience;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Inventory.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddEstablishmentContextInfrastructure();
        // L'outbox complète CorrelationId de l'enveloppe des événements (D7) : l'accesseur doit être résoluble hors du pipeline de l'API (tests, consommateurs).
        services.AddCorrelationId();
        services.AddDbContext<InventoryDbContext>((sp, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(InventoryDbContext).Assembly.FullName);
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null);
                }).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>()));

        services.AddScoped<IUnitOfWork, InventoryUnitOfWork>();
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<InventoryDbContext>());
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<IOutboxStore>(sp => new EfCoreOutboxStore(sp.GetRequiredService<InventoryDbContext>()));
        services.AddScoped<IInventoryItemRepository, InventoryItemRepository>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();
        services.AddApplicationRetryPipeline(configuration);
        services.AddOutboxProcessor(configuration);

        return services;
    }
}
