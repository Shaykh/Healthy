using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;

namespace Healthy.Patient.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>patient.registered</c> (publié par Patient lui-même, file <c>patient.identity-sync.registered</c>) : pose l'attribut <c>patient_id</c> du compte Keycloak (D6).
/// Rejouable depuis la file d'échec : écrire deux fois la même valeur est sans effet.
/// </summary>
public sealed class PatientRegisteredIdentitySyncHandler(IPatientIdentityAdmin identity, ILogger<PatientRegisteredIdentitySyncHandler> logger) : IIntegrationEventHandler<PatientRegisteredIntegrationEvent>
{
    public async Task HandleAsync(PatientRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(integrationEvent.KeycloakUserId))
            throw new PermanentIntegrationEventException("patient.registered carries no identity subject.");

        await identity.SetPatientIdAsync(integrationEvent.KeycloakUserId, integrationEvent.PatientId, cancellationToken);
        logger.LogInformation("Identity of patient {PatientId} synchronised (patient_id claim).", integrationEvent.PatientId);
    }
}

/// <summary>
/// Consomme <c>patient.phone-changed</c> (file <c>patient.identity-sync.phone-changed</c>) : change le nom d'utilisateur et le téléphone du compte Keycloak, puis ferme toutes ses sessions
/// (RG-080, D9). Le numéro est celui de l'événement, jamais journalisé.
/// </summary>
public sealed class PatientPhoneChangedIdentitySyncHandler(
    IPatientAccountRepository accounts,
    IPatientSystemAccess systemAccess,
    IPatientIdentityAdmin identity,
    ILogger<PatientPhoneChangedIdentitySyncHandler> logger) : IIntegrationEventHandler<PatientPhoneChangedIntegrationEvent>
{
    public async Task HandleAsync(PatientPhoneChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        // Message consommé : aucun jeton de patient ; accès système borné à la lecture de la fiche (motif nommé, RLS de Patients).
        using var systemScope = systemAccess.Begin(PatientSystemReason.IdentitySynchronisation);
        var patient = await accounts.FindAsync(integrationEvent.PatientId, cancellationToken)
            ?? throw new PermanentIntegrationEventException($"Patient {integrationEvent.PatientId} is unknown; its identity cannot be synchronised.");
        if (patient.KeycloakUserId is not { } subject)
        {
            logger.LogInformation("Patient {PatientId} has no identity account any more; phone change not synchronised.", patient.Id);
            return;
        }

        await identity.ChangePhoneAsync(subject, integrationEvent.NewPhone, cancellationToken);
        await identity.LogoutAllSessionsAsync(subject, cancellationToken);
        logger.LogInformation("Phone of patient {PatientId} synchronised and sessions closed.", patient.Id);
    }
}

/// <summary>
/// Consomme <c>patient.deletion-requested</c> (file <c>patient.identity-sync.deletion-requested</c>) : ferme toutes les sessions du compte (D10) ; toute requête authentifiée ultérieure du patient
/// est donc une reconnexion par OTP.
/// </summary>
public sealed class PatientDeletionRequestedIdentitySyncHandler(
    IPatientAccountRepository accounts,
    IPatientSystemAccess systemAccess,
    IPatientIdentityAdmin identity,
    ILogger<PatientDeletionRequestedIdentitySyncHandler> logger) : IIntegrationEventHandler<PatientDeletionRequestedIntegrationEvent>
{
    public async Task HandleAsync(PatientDeletionRequestedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        // Message consommé : aucun jeton de patient ; accès système borné à la lecture de la fiche (motif nommé, RLS de Patients).
        using var systemScope = systemAccess.Begin(PatientSystemReason.IdentitySynchronisation);
        var patient = await accounts.FindAsync(integrationEvent.PatientId, cancellationToken)
            ?? throw new PermanentIntegrationEventException($"Patient {integrationEvent.PatientId} is unknown; its sessions cannot be closed.");
        if (patient.KeycloakUserId is not { } subject)
            return;

        await identity.LogoutAllSessionsAsync(subject, cancellationToken);
        logger.LogInformation("Sessions of patient {PatientId} closed after the deletion request.", patient.Id);
    }
}

/// <summary>
/// Consomme <c>patient.account-deleted</c> (file <c>patient.identity-sync.account-deleted</c>) : supprime le compte Keycloak. Le patient étant anonymisé et délié de son compte, l'identifiant du
/// compte est lu sur la demande de suppression exécutée (sous le contexte du patient, RLS), puis effacé ; un rejeu après succès ne trouve plus rien à faire.
/// </summary>
public sealed class PatientAccountDeletedIdentitySyncHandler(
    IPatientAccountRepository accounts,
    IPatientIdentityAdmin identity,
    IEstablishmentContextAccessor contextAccessor,
    IUnitOfWork unitOfWork,
    ILogger<PatientAccountDeletedIdentitySyncHandler> logger) : IIntegrationEventHandler<PatientAccountDeletedIntegrationEvent>
{
    public async Task HandleAsync(PatientAccountDeletedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        using (contextAccessor.Use(null, integrationEvent.PatientId))
        {
            var request = await accounts.FindExecutedDeletionRequestAsync(integrationEvent.PatientId, cancellationToken);
            if (request?.KeycloakUserId is not { } subject)
                return;

            await identity.DeleteUserAsync(subject, cancellationToken);
            request.ClearKeycloakUserId();
            await unitOfWork.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Identity account of patient {PatientId} deleted.", integrationEvent.PatientId);
        }
    }
}
