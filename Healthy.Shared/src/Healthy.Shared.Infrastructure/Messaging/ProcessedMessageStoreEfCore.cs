using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Implémentation durable de <see cref="IProcessedMessageStore"/> sur Entity Framework Core et PostgreSQL.
/// À utiliser dès que plusieurs instances consomment ou que les redémarrages ne doivent pas retraiter un message déjà géré.
/// Le DbContext doit implémenter <see cref="IProcessedMessageStoreDbContext"/> et mapper <see cref="ProcessedIntegrationMessage"/>
/// sur la table <c>ProcessedIntegrationMessages</c> (colonnes <c>MessageId</c>, <c>ProcessedAtUtc</c>, <c>ExpiresAtUtc</c>).
/// Le claim est atomique : <c>INSERT … ON CONFLICT ("MessageId") DO UPDATE … WHERE "ExpiresAtUtc" &lt; now()</c> (D4). Les durées
/// (claim « en cours » 5 min, message « traité » 7 jours) viennent de <see cref="ProcessedMessageOptions"/>, et l'horloge est celle de la base.
/// </summary>
public sealed class ProcessedMessageStoreEfCore : IProcessedMessageStore
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ProcessedMessageOptions _options;

    /// <summary>Crée le magasin. Il est un singleton : chaque appel ouvre sa propre portée pour obtenir un DbContext.</summary>
    public ProcessedMessageStoreEfCore(IServiceProvider serviceProvider, IOptions<ProcessedMessageOptions> options)
    {
        _serviceProvider = serviceProvider;
        _options = options.Value.Validate();
    }

    /// <inheritdoc />
    public async Task<bool> HasBeenProcessedAsync(string messageId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(messageId)) return false;
        using var scope = _serviceProvider.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();
        var now = DateTime.UtcNow;
        return await ctx.ProcessedIntegrationMessages
            .AsNoTracking()
            .AnyAsync(e => e.MessageId == messageId && e.ExpiresAtUtc > now, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryClaimAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(messageId)) return false;
        var seconds = (ttl ?? _options.ClaimTtl).TotalSeconds;

        using var scope = _serviceProvider.CreateScope();
        var dbContext = (DbContext)scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();

        try
        {
            // Une seule instruction atomique : insère, ou reprend une ligne dont le claim a expiré. Aucune ligne affectée = déjà réservé ou traité.
            var rows = await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "ProcessedIntegrationMessages" ("MessageId", "ProcessedAtUtc", "ExpiresAtUtc")
                VALUES ({messageId}, now(), now() + make_interval(secs => {seconds}))
                ON CONFLICT ("MessageId") DO UPDATE
                SET "ProcessedAtUtc" = EXCLUDED."ProcessedAtUtc", "ExpiresAtUtc" = EXCLUDED."ExpiresAtUtc"
                WHERE "ProcessedIntegrationMessages"."ExpiresAtUtc" < now()
                """, cancellationToken);
            return rows > 0;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // Autre contrainte d'unicité de la table que la clé primaire (D3) : le message est déjà connu.
            return false;
        }
    }

    /// <inheritdoc />
    public async Task RemoveClaimAsync(string messageId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(messageId)) return;
        using var scope = _serviceProvider.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();
        await ctx.ProcessedIntegrationMessages
            .Where(e => e.MessageId == messageId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task MarkProcessedAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(messageId)) return;
        var seconds = (ttl ?? _options.ProcessedTtl).TotalSeconds;

        using var scope = _serviceProvider.CreateScope();
        var dbContext = (DbContext)scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();

        // Prolonge l'expiration à la durée « traité » ; recrée la ligne si le claim a disparu entre-temps (purge).
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ProcessedIntegrationMessages" ("MessageId", "ProcessedAtUtc", "ExpiresAtUtc")
            VALUES ({messageId}, now(), now() + make_interval(secs => {seconds}))
            ON CONFLICT ("MessageId") DO UPDATE
            SET "ProcessedAtUtc" = EXCLUDED."ProcessedAtUtc", "ExpiresAtUtc" = EXCLUDED."ExpiresAtUtc"
            """, cancellationToken);
    }
}
