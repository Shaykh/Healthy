using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

// EF1002 : les seuls éléments interpolés dans le SQL sont des identifiants (table, colonnes) lus dans le modèle EF et cités par ProcessedMessageTable ;
// les valeurs (MessageId, durées) sont toujours passées en paramètres (REV-02-006).
#pragma warning disable EF1002

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Implémentation durable de <see cref="IProcessedMessageStore"/> sur Entity Framework Core et PostgreSQL.
/// À utiliser dès que plusieurs instances consomment ou que les redémarrages ne doivent pas retraiter un message déjà géré.
/// Le DbContext doit implémenter <see cref="IProcessedMessageStoreDbContext"/> et mapper <see cref="ProcessedIntegrationMessage"/>
/// (colonnes <c>MessageId</c>, <c>ProcessedAtUtc</c> nulle tant que le message est « en cours », <c>ExpiresAtUtc</c>) ; le nom de la table et
/// des colonnes est lu dans le modèle EF (REV-02-006).
/// Le claim est atomique : <c>INSERT … ON CONFLICT ("MessageId") DO UPDATE … WHERE "ExpiresAtUtc" &lt; now()</c> (D4). Quand il est refusé,
/// <c>ProcessedAtUtc</c> distingue « traité » de « en cours » (REV-02-001). Les durées (claim « en cours » 5 min, message « traité » 7 jours)
/// viennent de <see cref="ProcessedMessageOptions"/>, et <b>toutes les comparaisons de dates utilisent l'horloge de la base</b> (<c>now()</c>).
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
        var dbContext = (DbContext)scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();
        var t = ProcessedMessageTable.From(dbContext);

        // Horloge de la base (REV-02-006) : la même que le claim et la purge.
        var rows = await dbContext.Database
            .SqlQueryRaw<bool>($"SELECT EXISTS (SELECT 1 FROM {t.Table} WHERE {t.MessageId} = {{0}} AND {t.ExpiresAtUtc} > now()) AS \"Value\"", messageId)
            .ToListAsync(cancellationToken);
        return rows.Count > 0 && rows[0];
    }

    /// <inheritdoc />
    public async Task<ClaimResult> TryClaimAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
    {
        // Un identifiant vide n'est pas réservable : traité comme déjà connu (comportement historique : acquittement sans traitement).
        if (string.IsNullOrEmpty(messageId)) return ClaimResult.AlreadyProcessed;
        var seconds = (ttl ?? _options.ClaimTtl).TotalSeconds;

        using var scope = _serviceProvider.CreateScope();
        var dbContext = (DbContext)scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();
        var t = ProcessedMessageTable.From(dbContext);

        try
        {
            // Une seule instruction atomique : insère un claim « en cours » (ProcessedAtUtc nul), ou reprend une ligne expirée.
            // Aucune ligne affectée = un enregistrement non expiré existe : il faut lire son état pour savoir s'il est traité ou en cours.
            var rows = await dbContext.Database.ExecuteSqlRawAsync(
                $$"""
                INSERT INTO {{t.Table}} AS t ({{t.MessageId}}, {{t.ProcessedAtUtc}}, {{t.ExpiresAtUtc}})
                VALUES ({0}, NULL, now() + make_interval(secs => {1}))
                ON CONFLICT ({{t.MessageId}}) DO UPDATE
                SET {{t.ProcessedAtUtc}} = NULL, {{t.ExpiresAtUtc}} = EXCLUDED.{{t.ExpiresAtUtc}}
                WHERE t.{{t.ExpiresAtUtc}} < now()
                """, [messageId, seconds], cancellationToken);
            if (rows > 0) return ClaimResult.Claimed;

            var processed = await dbContext.Database
                .SqlQueryRaw<bool>($"SELECT ({t.ProcessedAtUtc} IS NOT NULL) AS \"Value\" FROM {t.Table} WHERE {t.MessageId} = {{0}}", messageId)
                .ToListAsync(cancellationToken);

            // Ligne disparue entre-temps (RemoveClaimAsync d'une autre instance) : le message sera retenté, il ne peut pas être acquitté sans traitement.
            return processed.Count > 0 && processed[0] ? ClaimResult.AlreadyProcessed : ClaimResult.InProgress;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // Autre contrainte d'unicité de la table que la clé primaire (D3) : le message est déjà connu.
            return ClaimResult.AlreadyProcessed;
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
        var t = ProcessedMessageTable.From(dbContext);

        // Passe en « traité » (ProcessedAtUtc renseignée) et prolonge l'expiration à la durée « traité » ; recrée la ligne si le claim a disparu (purge).
        await dbContext.Database.ExecuteSqlRawAsync(
            $$"""
            INSERT INTO {{t.Table}} ({{t.MessageId}}, {{t.ProcessedAtUtc}}, {{t.ExpiresAtUtc}})
            VALUES ({0}, now(), now() + make_interval(secs => {1}))
            ON CONFLICT ({{t.MessageId}}) DO UPDATE
            SET {{t.ProcessedAtUtc}} = EXCLUDED.{{t.ProcessedAtUtc}}, {{t.ExpiresAtUtc}} = EXCLUDED.{{t.ExpiresAtUtc}}
            """, [messageId, seconds], cancellationToken);
    }
}
