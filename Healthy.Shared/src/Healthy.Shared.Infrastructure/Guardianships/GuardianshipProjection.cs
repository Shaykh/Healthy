using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Guardianships;

/// <summary>
/// Applique les événements <c>patient.dependent-*</c> à la projection <c>guardianships</c> (D5). <b>Idempotent</b> (rejouer un événement ne change rien) et
/// <b>insensible à l'ordre</b> : chaque ligne retient la date du dernier événement appliqué et ignore tout événement plus ancien ; un retrait est une pierre
/// tombale. À date égale, l'événement est appliqué (résultat identique si c'est le même événement).
/// </summary>
/// <typeparam name="TContext">Contexte EF Core du service.</typeparam>
public sealed class GuardianshipProjection<TContext>(TContext context) where TContext : DbContext, IGuardianshipsDbContext
{
    /// <summary>Applique <c>patient.dependent-added</c>.</summary>
    public Task ApplyAsync(DependentAddedIntegrationEvent e, CancellationToken cancellationToken = default) =>
        UpsertAsync(e.DependentPatientId, e.GuardianPatientId, e.OccurredOn, entry =>
        {
            entry.GuardianKind = KindOf(e.GuardianKind, e.LegalRepresentative);
            entry.Relationship = e.Relationship;
            entry.RemovedAt = null;
        }, cancellationToken);

    /// <summary>Applique <c>patient.dependent-guardian-added</c>.</summary>
    public Task ApplyAsync(DependentGuardianAddedIntegrationEvent e, CancellationToken cancellationToken = default) =>
        UpsertAsync(e.DependentPatientId, e.GuardianPatientId, e.OccurredOn, entry =>
        {
            entry.GuardianKind = KindOf(e.GuardianKind, null);
            entry.RemovedAt = null;
        }, cancellationToken);

    /// <summary>Applique <c>patient.dependent-updated</c> ; la ligne est créée si l'ajout n'est pas encore arrivé.</summary>
    public Task ApplyAsync(DependentUpdatedIntegrationEvent e, CancellationToken cancellationToken = default) =>
        UpsertAsync(e.DependentPatientId, e.GuardianPatientId, e.OccurredOn, entry =>
        {
            entry.GuardianKind = KindOf(e.GuardianKind, null);
            entry.Relationship = e.Relationship;
        }, cancellationToken);

    /// <summary>Applique <c>patient.dependent-removed</c> (pierre tombale).</summary>
    public Task ApplyAsync(DependentRemovedIntegrationEvent e, CancellationToken cancellationToken = default) =>
        UpsertAsync(e.DependentPatientId, e.GuardianPatientId, e.OccurredOn, entry => entry.RemovedAt = e.RemovedAt, cancellationToken);

    private static string KindOf(string kind, bool? legalRepresentative) =>
        !string.IsNullOrWhiteSpace(kind) ? kind
        : legalRepresentative == true ? GuardianshipEntry.LegalRepresentative
        : legalRepresentative == false ? GuardianshipEntry.Caregiver
        : string.Empty;

    private async Task UpsertAsync(Guid dependentId, Guid guardianId, DateTime occurredOn, Action<GuardianshipEntry> apply, CancellationToken cancellationToken)
    {
        var entry = await context.Guardianships.FindAsync([dependentId, guardianId], cancellationToken);
        var isNew = entry is null;
        if (entry is null)
        {
            entry = new GuardianshipEntry { DependentPatientId = dependentId, GuardianPatientId = guardianId, LastEventAt = DateTime.MinValue };
            context.Guardianships.Add(entry);
        }
        else if (entry.LastEventAt > occurredOn)
        {
            return; // événement plus ancien que l'état : ignoré
        }

        var previousKind = entry.GuardianKind;
        apply(entry);
        // Une nature vide (événement qui ne la porte pas) ne doit pas effacer une nature déjà connue.
        if (string.IsNullOrEmpty(entry.GuardianKind) && !string.IsNullOrEmpty(previousKind))
            entry.GuardianKind = previousKind;
        entry.LastEventAt = occurredOn;

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (isNew)
        {
            // Livraison concurrente de la même paire : on détache et on relance, le consommateur rejouera le message.
            context.Entry(entry).State = EntityState.Detached;
            throw;
        }
    }
}
