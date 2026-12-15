using Healthy.Patient.Domain.Accounts;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Accounts;

/// <summary>Conversions du compte patient vers les réponses du contrat.</summary>
public static class AccountMappings
{
    /// <summary>
    /// Profil complet. <paramref name="link"/> est le lien de l'appelant quand le profil est lu comme personne à charge (<c>relationship</c>, <c>legalRepresentative</c>) ;
    /// <paramref name="guardians"/> n'est renseignée que par la liste des personnes à charge (EVO-13-001).
    /// </summary>
    public static PatientProfileResponse ToProfile(this PatientAggregate patient, IReadOnlyList<Coverage> coverages, Dependency? link = null, IReadOnlyList<DependentGuardianDto>? guardians = null) => new(
        patient.Id,
        patient.FirstName,
        patient.LastName,
        patient.DateOfBirth,
        patient.Gender,
        patient.PhoneNumber,
        patient.Email,
        patient.CommuneCode,
        patient.Address,
        patient.EmergencyContactName is null && patient.EmergencyContactPhone is null ? null : new EmergencyContactDto(patient.EmergencyContactName, patient.EmergencyContactPhone),
        patient.Status.ToContract(),
        patient.DeletionEffectiveAt,
        patient.DeletionCancelledAt,
        patient.MissingFields(),
        link?.Relationship,
        link?.LegalRepresentative,
        coverages.Select(c => new CoverageDto(c.Kind, c.Number, c.InsurerCode, c.ValidTo)).ToList(),
        guardians);
}
