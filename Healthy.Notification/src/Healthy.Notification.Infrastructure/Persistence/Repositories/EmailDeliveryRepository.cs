using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Notification.Infrastructure.Persistence.Repositories;

/// <summary>Dépôt du journal des e-mails envoyés.</summary>
public sealed class EmailDeliveryRepository(NotificationDbContext context) : IEmailDeliveryRepository
{
    public Task<bool> ExistsAsync(Guid sourceEventId, string template, string recipient, CancellationToken cancellationToken = default) =>
        context.EmailDeliveries.AnyAsync(d => d.SourceEventId == sourceEventId && d.Template == template && d.Recipient == recipient, cancellationToken);

    public async Task AddAsync(EmailDelivery delivery, CancellationToken cancellationToken = default) =>
        await context.EmailDeliveries.AddAsync(delivery, cancellationToken);
}
