using Healthy.Shared.Application.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Healthy.Shared.Infrastructure.Persistence;

/// <summary>
/// Traduit une violation d'unicité PostgreSQL (<c>23505</c>) en <see cref="UniqueConstraintViolationException"/> (D8), pour que la couche
/// Application ne dépende ni de Npgsql ni de <see cref="DbUpdateException"/>. Utilisé par les implémentations de <see cref="IUnitOfWork"/>.
/// </summary>
public static class UniqueViolationTranslation
{
    /// <summary>
    /// Renvoie l'exception traduite si <paramref name="exception"/> a pour cause une <see cref="PostgresException"/> de <c>SqlState</c> <c>23505</c>,
    /// sinon <c>null</c> (les autres <see cref="DbUpdateException"/> ne sont pas converties).
    /// </summary>
    public static UniqueConstraintViolationException? TryTranslate(DbUpdateException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres
            ? new UniqueConstraintViolationException(postgres.ConstraintName, exception)
            : null;
    }

    /// <summary>
    /// Enregistre les changements du contexte et traduit une violation d'unicité en <see cref="UniqueConstraintViolationException"/> ;
    /// toute autre exception remonte telle quelle.
    /// </summary>
    public static async Task SaveChangesTranslatingUniqueViolationsAsync(this DbContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            var translated = TryTranslate(ex);
            if (translated is null)
                throw;
            throw translated;
        }
    }
}
