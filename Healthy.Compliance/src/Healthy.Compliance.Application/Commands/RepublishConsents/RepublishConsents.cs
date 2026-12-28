using FluentValidation;
using Healthy.Compliance.Application.DomainEvents.Handlers;
using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Compliance;

namespace Healthy.Compliance.Application.Commands.RepublishConsents;

/// <summary>
/// Commande de rattrapage <c>republish-consents</c> (itération 16), lancée par l'exploitant (<c>dotnet Healthy.Compliance.Api.dll republish-consents</c>, voir docs/RUNBOOKS.md) ; renvoie
/// le nombre d'événements écrits dans l'outbox.
/// </summary>
public sealed record RepublishConsentsCommand : ICommand<Result<int>>;

/// <summary>Validateur de <see cref="RepublishConsentsCommand"/> (aucun paramètre).</summary>
public sealed class RepublishConsentsCommandValidator : AbstractValidator<RepublishConsentsCommand>;

/// <summary>
/// Republie <c>compliance.consent-granted</c> pour chaque consentement au traitement des données en vigueur (projection d'Appointment). Chaque consentement est lu sous le contexte de son
/// patient (RLS). Rejouable : la projection est insensible au rejeu. Aucune donnée nouvelle, aucun identifiant dans les journaux.
/// </summary>
public sealed class RepublishConsentsCommandHandler(
    IConsentRepository repository,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork) : ICommandHandler<RepublishConsentsCommand, Result<int>>
{
    public async Task<Result<int>> HandleAsync(RepublishConsentsCommand command, CancellationToken cancellationToken)
    {
        var count = 0;
        foreach (var patientId in await repository.ListPatientIdsWithActiveConsentAsync(ConsentKinds.DataProcessing, cancellationToken))
        {
            using (contextAccessor.Use(null, patientId))
            {
                if (await repository.GetActiveAsync(patientId, ConsentKinds.DataProcessing, cancellationToken) is not { } consent)
                    continue;

                await outboxWriter.EnqueueAsync(
                    ConsentGrantedEventHandler.RoutingKey,
                    new ConsentGrantedIntegrationEvent
                    {
                        ConsentId = consent.Id,
                        PatientId = consent.PatientId,
                        Kind = consent.Kind,
                        Version = consent.Version,
                        GrantedByPatientId = consent.GrantedByPatientId,
                        OccurredOn = consent.GrantedAt
                    },
                    cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                count++;
            }
        }

        return Result.Success(count);
    }
}
