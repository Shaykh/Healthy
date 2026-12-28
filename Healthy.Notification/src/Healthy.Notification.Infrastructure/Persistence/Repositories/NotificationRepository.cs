using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implémentation du repository des notifications avec EF Core.
/// </summary>
public sealed class NotificationRepository(NotificationDbContext context) : INotificationRepository
{
    /// <summary>Nom de l'index unique d'idempotence <c>(SourceEventId, TargetId, Type)</c> (D1, D9).</summary>
    internal const string IdempotencyIndexName = "IX_Notifications_SourceEventId_TargetId_Type_Unique";

    private readonly NotificationDbContext _context = context;

    public async Task<Result> AddAsync(NotificationEntity notification, CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.Notifications.AddAsync(notification, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException ex) when (UniqueViolationTranslation.TryTranslate(ex)?.ConstraintName == IdempotencyIndexName)
        {
            // Violation de l'index d'idempotence (D8, D9) : la notification de cet événement existe déjà (livraison en double ou concurrente).
            return Result.Failure(Error.Duplicate($"A notification already exists for this event: {ex.Message}"));
        }
        catch (Exception ex)
        {
            // Toute autre erreur d'enregistrement, y compris une autre DbUpdateException, n'est plus convertie en Conflict : elle est réessayée.
            return Result.Failure(Error.Internal($"Error adding notification: {ex.Message}"));
        }
    }
}
