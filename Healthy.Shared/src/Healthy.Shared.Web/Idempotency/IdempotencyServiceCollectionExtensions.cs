using Healthy.Shared.Infrastructure.Caching;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace Healthy.Shared.Web.Idempotency;

/// <summary>Enregistrement de l'idempotence des écritures (D8).</summary>
public static class IdempotencyServiceCollectionExtensions
{
    /// <summary>
    /// Enregistre le filtre d'idempotence, ses options (section <c>Idempotency</c>) et le magasin : Redis (<c>SET … NX PX</c>) si
    /// <c>Redis:ConnectionString</c> est renseignée, sinon un magasin en mémoire verrouillé (instance unique). Idempotent : un second appel est sans effet.
    /// </summary>
    public static IServiceCollection AddIdempotency(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        // Le filtre inclut l'établissement actif dans la clé (REV-09-005) : le contexte d'établissement doit exister (enregistrement idempotent).
        services.AddEstablishmentContextInfrastructure();
        services.AddOptions<IdempotencyOptions>().Bind(configuration.GetSection(IdempotencyOptions.SectionName));
        services.TryAddTransient<IdempotencyFilter>();

        var redisConnectionString = configuration.GetSection(RedisCacheExtensions.ConfigurationSectionName)["ConnectionString"];
        if (string.IsNullOrWhiteSpace(redisConnectionString))
        {
            services.TryAddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();
        }
        else
        {
            services.TryAddSingleton<IConnectionMultiplexer>(_ =>
            {
                var options = ConfigurationOptions.Parse(redisConnectionString.Trim());
                options.AbortOnConnectFail = false;
                return ConnectionMultiplexer.Connect(options);
            });
            services.TryAddSingleton<IIdempotencyStore, RedisIdempotencyStore>();
        }

        return services;
    }
}
