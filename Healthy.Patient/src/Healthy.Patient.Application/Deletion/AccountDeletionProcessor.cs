using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;

namespace Healthy.Patient.Application.Deletion;

/// <summary>
/// Exécute la suppression d'un compte patient arrivé à échéance (RG-007, D10) : dans la transaction qui verrouille sa ligne (<c>FOR UPDATE SKIP LOCKED</c>, une seule instance), retire ses liens de
/// responsabilité (un <c>patient.dependent-removed</c> par lien, pour les projections), anonymise les proches qui n'avaient pas d'autre responsable, supprime ses couvertures et ses favoris (D8, RG-028), clôt la demande,
/// anonymise ses données administratives et publie <c>patient.account-deleted</c> (identifiants seuls : le compte et les proches anonymisés). La suppression du compte d'identité est faite par le consommateur de cet événement
/// (rejouable) ; Notification envoie le SMS de confirmation puis purge le contact ; les consentements sont conservés (preuve) ; factures et paiements aussi.
/// Deux représentants légaux d'un même mineur ne peuvent pas être tous deux en attente (REV-13-007 : chaque demande et chaque retrait de lien est refusé si l'autre représentant légal est en attente) ;
/// si une concurrence stricte le permet, les échéances sont traitées une à une et seule la dernière anonymise le mineur (un autre responsable existe encore tant que son lien n'est pas retiré).
/// À appeler sous le contexte du patient (RLS par <c>app.patient_id</c>) : voir la tâche de fond.
/// </summary>
public sealed class AccountDeletionProcessor(
    IDueAccountDeletions due,
    IPatientAccountRepository accounts,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<AccountDeletionProcessor> logger,
    IFavoriteRepository favorites)
{
    /// <summary>Traite le patient ; renvoie <see langword="false"/> si une autre instance le traite ou s'il n'est plus échu.</summary>
    public async Task<bool> ProcessAsync(Guid patientId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var processed = await due.TryProcessAsync(patientId, now, token => DeleteAsync(patientId, now, token), cancellationToken);
        if (processed)
            logger.LogInformation("Patient account {PatientId} deleted (administrative data anonymised).", patientId);

        return processed;
    }

    private async Task DeleteAsync(Guid patientId, DateTime now, CancellationToken cancellationToken)
    {
        var patient = await accounts.FindAsync(patientId, cancellationToken)
            ?? throw new InvalidOperationException($"Patient {patientId} disappeared during its account deletion.");
        var today = DateOnly.FromDateTime(now);

        var links = await accounts.GetDependenciesOfGuardianAsync(patientId, cancellationToken);
        var anonymisedDependentIds = new List<Guid>();
        foreach (var link in links)
        {
            var guardians = await accounts.GetGuardiansOfAsync(link.DependentPatientId, cancellationToken);
            if (guardians.All(g => g.GuardianPatientId == patientId) && await accounts.FindAsync(link.DependentPatientId, cancellationToken) is { } dependent)
            {
                dependent.Anonymise(now);
                anonymisedDependentIds.Add(dependent.Id);
            }
        }

        // RLS de Patients : la fiche d'un proche n'est écrivable que tant que le lien du responsable existe (patient_is_guardian_of). Les anonymisations sont donc enregistrées
        // AVANT le retrait des liens, dans la même transaction (ouverte par la source des suppressions échues).
        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var link in links)
        {
            accounts.RemoveDependency(link);
            await outboxWriter.EnqueueAsync(
                "patient.dependent-removed",
                new DependentRemovedIntegrationEvent { DependentPatientId = link.DependentPatientId, GuardianPatientId = patientId, RemovedAt = now, OccurredOn = now },
                cancellationToken);
        }

        await accounts.ReplaceCoveragesAsync(patientId, [], cancellationToken);
        await favorites.RemoveAllAsync(patientId, cancellationToken);

        var request = await accounts.FindOpenDeletionRequestAsync(patientId, cancellationToken);
        if (request is null)
        {
            request = DeletionRequest.Open(patientId, patient.KeycloakUserId, patient.DeletionRequestedAt ?? today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
            await accounts.AddDeletionRequestAsync(request, cancellationToken);
        }

        request.MarkExecuted(now);
        patient.Anonymise(now);
        await outboxWriter.EnqueueAsync(
            "patient.account-deleted", new PatientAccountDeletedIntegrationEvent { PatientId = patientId, AnonymisedDependentIds = anonymisedDependentIds, OccurredOn = now }, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
