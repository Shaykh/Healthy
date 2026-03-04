using Healthy.Shared.Application.Common;

namespace Healthy.Appointment.Infrastructure.Persistence;

public sealed class AppointmentUnitOfWork(AppointmentDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);
}
