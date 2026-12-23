using Healthy.Appointment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>
/// Verrou consultatif par praticien (D5) : <c>pg_advisory_lock</c> de session sur une connexion que le contexte garde ouverte jusqu'à la libération. Le verrou est
/// libéré explicitement avant la fermeture de la connexion (qui retourne au pool) ; si le processus tombe, la fin de la session le libère. Le <c>SaveChanges</c> du
/// handler s'exécute sur la même connexion, donc sous le verrou.
/// </summary>
internal sealed class ProfessionalLock(AppointmentDbContext context) : IProfessionalLock
{
    /// <inheritdoc />
    public async Task<IAsyncDisposable> AcquireAsync(Guid professionalId, CancellationToken cancellationToken = default)
    {
        var key = ToKey(professionalId);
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

    /// <summary>Clé de 64 bits dérivée de l'identifiant (stable d'un processus à l'autre).</summary>
    internal static long ToKey(Guid professionalId)
    {
        var bytes = professionalId.ToByteArray();
        return BitConverter.ToInt64(bytes, 0) ^ BitConverter.ToInt64(bytes, 8);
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
