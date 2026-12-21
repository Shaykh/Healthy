using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;

namespace Healthy.Directory.Application.IntegrationEvents;

/// <summary>
/// Projette <c>staff.professional-profile-changed</c> (D4) dans <c>PractitionerProfiles</c> puis recalcule les lignes de recherche du praticien dans chacun de ses
/// établissements. L'événement porte l'état complet des attributs publics : le rejeu est sans effet de bord, et un événement plus ancien que l'état courant est ignoré.
/// Un genre hors de la liste fermée (<c>female</c>, <c>male</c>) est tenu pour non renseigné.
/// </summary>
public sealed class ProfessionalProfileChangedIntegrationEventHandler(
    ISearchProjectionRepository projections,
    IUnitOfWork unitOfWork,
    ISearchProjector projector,
    ILogger<ProfessionalProfileChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<ProfessionalProfileChangedIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalProfileChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var gender = integrationEvent.Gender is { } value && SearchKinds.Genders.Contains(value) ? value : null;
        var profile = await projections.GetProfileAsync(integrationEvent.ProfessionalId, cancellationToken);
        if (profile is null)
        {
            await projections.AddProfileAsync(
                PractitionerProfile.Create(
                    integrationEvent.ProfessionalId, integrationEvent.DisplayName, gender, integrationEvent.Profession, integrationEvent.SpecialtyCodes, integrationEvent.Bio, integrationEvent.OccurredOn),
                cancellationToken);
        }
        else if (!profile.Apply(integrationEvent.DisplayName, gender, integrationEvent.Profession, integrationEvent.SpecialtyCodes, integrationEvent.Bio, integrationEvent.OccurredOn))
        {
            logger.LogInformation("Professional {ProfessionalId} profile event is older than the current state; ignored.", integrationEvent.ProfessionalId);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await projector.RebuildProfessionalAsync(integrationEvent.ProfessionalId, cancellationToken);
    }
}
