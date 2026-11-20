using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Infrastructure.Persistence.Repositories;

/// <summary>
/// Entity Framework Core implementation of the notification repository.
/// </summary>
public sealed class NotificationRepository(NotificationDbContext context) : INotificationRepository
{
    /// <summary>Nom de l'index unique d'idempotence <c>(SourceEventId, TargetId, Type)</c> (créé par la tâche 9 de l'itération 02).</summary>
    internal const string IdempotencyIndexName = "IX_Notifications_SourceEventId_TargetId_Type_Unique";

    private readonly NotificationDbContext _context = context;

    public async Task<Result<NotificationEntity>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n => n.Id == id, cancellationToken);

            if (notification == null)
                return Result.Failure<NotificationEntity>(Error.NotFound("Notification", id));

            return Result.Success(notification);
        }
        catch (Exception ex)
        {
            return Result.Failure<NotificationEntity>(new Error("Internal", $"Error retrieving notification: {ex.Message}"));
        }
    }

    public async Task<Result<IEnumerable<NotificationEntity>>> GetByTargetAsync(
        Guid targetId,
        string? targetType = null,
        string? type = null,
        bool? unreadOnly = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Notifications.Where(n => n.TargetId == targetId);

            if (!string.IsNullOrWhiteSpace(targetType))
                query = query.Where(n => n.TargetType == targetType);

            if (!string.IsNullOrWhiteSpace(type))
                query = query.Where(n => n.Type == type);

            if (unreadOnly == true)
                query = query.Where(n => n.ReadAt == null);

            var list = await query
                .OrderByDescending(n => n.OccurredAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return Result.Success<IEnumerable<NotificationEntity>>(list);
        }
        catch (Exception ex)
        {
            return Result.Failure<IEnumerable<NotificationEntity>>(new Error("Internal", $"Error retrieving notifications: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetTotalCountByTargetAsync(
        Guid targetId,
        string? targetType = null,
        string? type = null,
        bool? unreadOnly = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Notifications.Where(n => n.TargetId == targetId);

            if (!string.IsNullOrWhiteSpace(targetType))
                query = query.Where(n => n.TargetType == targetType);

            if (!string.IsNullOrWhiteSpace(type))
                query = query.Where(n => n.Type == type);

            if (unreadOnly == true)
                query = query.Where(n => n.ReadAt == null);

            var count = await query.CountAsync(cancellationToken);
            return Result.Success(count);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error counting notifications: {ex.Message}"));
        }
    }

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
            return Result.Failure(new Error("Internal", $"Error adding notification: {ex.Message}"));
        }
    }

    public async Task<Result> UpdateAsync(NotificationEntity notification, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.Notifications.Update(notification);
            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            return Result.Failure(Error.Conflict($"Concurrency conflict updating notification: {ex.Message}"));
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure(Error.Conflict($"Error updating notification: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error("Internal", $"Error updating notification: {ex.Message}"));
        }
    }
}
