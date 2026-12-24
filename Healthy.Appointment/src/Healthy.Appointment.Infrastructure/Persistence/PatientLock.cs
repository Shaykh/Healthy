using Healthy.Appointment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>Verrou consultatif par patient (D4, RG-035) : <c>pg_advisory_lock</c> sur une connexion gardée ouverte jusqu'à la libération. La clé est distincte de celle du praticien (sel).</summary>
internal sealed class PatientLock(AppointmentDbContext context) : IPatientLock
{
    private const long Salt = 0x5041544C4F434B; // « PATLOCK »

    public async Task<IAsyncDisposable> AcquireAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var key = ProfessionalLock.ToKey(patientId) ^ Salt;
        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_lock({key})", cancellationToken);
        }
        catch
        {
            await context.Database.CloseConnectionAsync();
            throw;
        }

        return new Releaser(context, key);
    }

    private sealed class Releaser(AppointmentDbContext context, long key) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({key})");
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }
    }
}
