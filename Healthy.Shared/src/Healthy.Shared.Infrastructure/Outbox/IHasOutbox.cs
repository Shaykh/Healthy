using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Indique qu'un DbContext porte une table d'outbox. Utilisé par <c>OutboxWriter</c> et par le processeur d'outbox.
/// </summary>
public interface IHasOutbox
{
    /// <summary>Messages d'outbox du DbContext.</summary>
    DbSet<OutboxMessage> OutboxMessages { get; }
}
