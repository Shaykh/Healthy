using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Notification.Infrastructure.Persistence.Repositories;

/// <summary>Dépôt de la projection des téléphones des patients et du journal des SMS (tables transverses, sans RLS).</summary>
public sealed class PatientContactRepository(NotificationDbContext context) : IPatientContactRepository
{
    public Task<PatientContact?> GetAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        context.PatientContacts.FirstOrDefaultAsync(c => c.Id == patientId, cancellationToken);

    public async Task AddAsync(PatientContact contact, CancellationToken cancellationToken = default) =>
        await context.PatientContacts.AddAsync(contact, cancellationToken);

    public void Remove(PatientContact contact) => context.PatientContacts.Remove(contact);

    public Task<bool> SmsExistsAsync(Guid sourceEventId, string template, string recipient, CancellationToken cancellationToken = default) =>
        context.SmsLogs.AnyAsync(l => l.SourceEventId == sourceEventId && l.Template == template && l.Recipient == recipient, cancellationToken);

    public async Task AddSmsAsync(SmsLog log, CancellationToken cancellationToken = default) =>
        await context.SmsLogs.AddAsync(log, cancellationToken);
}
