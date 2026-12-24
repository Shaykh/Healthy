using FluentValidation;
using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;

namespace Healthy.Patient.Application.Commands.RepublishProfiles;

/// <summary>
/// Commande de rattrapage <c>republish-profiles</c> (itération 16), lancée par l'exploitant (<c>dotnet Healthy.Patient.Api.dll republish-profiles</c>, voir docs/RUNBOOKS.md) ; renvoie le
/// nombre d'événements écrits dans l'outbox.
/// </summary>
public sealed record RepublishProfilesCommand : ICommand<Result<int>>;

/// <summary>Validateur de <see cref="RepublishProfilesCommand"/> (aucun paramètre).</summary>
public sealed class RepublishProfilesCommandValidator : AbstractValidator<RepublishProfilesCommand>;

/// <summary>
/// Republie l'état courant des profils et des liens de responsabilité : <c>patient.profile-updated</c> (<c>ChangedFields</c> vide) pour chaque compte non supprimé et
/// <c>patient.dependent-added</c> pour chaque lien d'une personne à charge (comble aussi les projections <c>guardianships</c>). <c>patient.registered</c> n'est <b>pas</b> republié :
/// Notification et la synchronisation Keycloak agissent dessus. Rejouable (consommateurs idempotents et datés) ; aucune donnée nouvelle, aucune valeur dans les journaux.
/// </summary>
public sealed class RepublishProfilesCommandHandler(
    IPatientAccountRepository accounts,
    IPatientSystemAccess systemAccess,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RepublishProfilesCommand, Result<int>>
{
    public async Task<Result<int>> HandleAsync(RepublishProfilesCommand command, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> ids;
        using (systemAccess.Begin(PatientSystemReason.ProjectionRepublish))
            ids = await accounts.ListNotDeletedIdsAsync(cancellationToken);

        var count = 0;
        foreach (var id in ids)
        {
            using (contextAccessor.Use(null, id))
            {
                // Date prise avant la lecture : une modification faite pendant le rattrapage porte une date postérieure et l'emporte chez le consommateur.
                var now = timeProvider.GetUtcNow().UtcDateTime;
                var patient = await accounts.FindAsync(id, cancellationToken);
                if (patient is null || patient.Status == PatientStatus.Deleted)
                    continue;

                var published = 0;
                if (patient.KeycloakUserId is not null)
                {
                    await outboxWriter.EnqueueAsync(
                        "patient.profile-updated",
                        new PatientProfileUpdatedIntegrationEvent { PatientId = id, ChangedFields = [], UpdatedAt = patient.UpdatedAt, MissingFields = patient.MissingFields(), OccurredOn = now },
                        cancellationToken);
                    published++;
                }
                else
                {
                    foreach (var link in await accounts.GetGuardiansOfAsync(id, cancellationToken))
                    {
                        await outboxWriter.EnqueueAsync(
                            "patient.dependent-added",
                            new DependentAddedIntegrationEvent
                            {
                                GuardianPatientId = link.GuardianPatientId,
                                DependentPatientId = id,
                                Relationship = link.Relationship,
                                LegalRepresentative = link.LegalRepresentative,
                                GuardianKind = link.GuardianKind,
                                MissingFields = patient.MissingFields(),
                                OccurredOn = now
                            },
                            cancellationToken);
                        published++;
                    }
                }

                if (published > 0)
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                count += published;
            }
        }

        return Result.Success(count);
    }
}
