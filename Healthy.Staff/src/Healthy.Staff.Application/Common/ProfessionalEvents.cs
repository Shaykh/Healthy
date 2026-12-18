using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.Common;

/// <summary>Construction de <c>staff.professional-profile-changed</c> (consommé par Directory) : état complet des attributs publics, aucun e-mail.</summary>
internal static class ProfessionalEvents
{
    /// <summary>Événement décrivant l'état public courant du professionnel.</summary>
    public static ProfessionalProfileChangedIntegrationEvent ProfileChanged(Professional professional, DateTime occurredOn) => new()
    {
        ProfessionalId = professional.Id,
        DisplayName = professional.DisplayName,
        Gender = professional.Gender,
        Profession = professional.Profession,
        SpecialtyCodes = professional.SpecialtyCodes,
        Bio = professional.Bio,
        OccurredOn = occurredOn
    };
}
