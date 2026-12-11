namespace Healthy.Directory.Application.Abstractions;

/// <summary>
/// Retrouve les établissements dont un professionnel est membre actif, sans contexte d'établissement (D10) : un événement du professionnel
/// (<c>staff.professional-verified</c>, <c>staff.professional-suspended</c>) ne porte pas d'établissement. Implémentée sous le rôle de lecture « système »
/// (vue <c>practitioner_establishments</c>, identifiants seulement).
/// </summary>
public interface IPractitionerEstablishmentLookup
{
    /// <summary>Identifiants des établissements où le professionnel est membre actif avec le rôle de praticien.</summary>
    Task<IReadOnlyList<Guid>> GetEstablishmentIdsAsync(Guid professionalId, CancellationToken cancellationToken = default);
}
