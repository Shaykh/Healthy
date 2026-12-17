namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Publié (<c>staff.professional-profile-changed</c>) à l'inscription du professionnel puis à chaque modification de son profil (itération 14, D4). Porte l'état complet
/// des attributs publics de la fiche (pas un delta) : le rejeu et le désordre sont sans effet de bord. Consommé par Directory (projection <c>search_entries</c>).
/// Aucune adresse e-mail, aucun téléphone : classé <c>public</c>.
/// </summary>
[EventClassification(DataClassification.Public)]
public sealed record ProfessionalProfileChangedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Nom affiché : prénom et nom, tel que publié sur la fiche.</summary>
    public string DisplayName { get; init; } = string.Empty;
    /// <summary>Genre : <c>female</c> ou <c>male</c> ; <see langword="null"/> si non renseigné.</summary>
    public string? Gender { get; init; }
    /// <summary>Code de la profession (référentiel <c>professions</c>).</summary>
    public string? Profession { get; init; }
    /// <summary>Codes des spécialités (référentiel <c>specialties</c>).</summary>
    public IReadOnlyList<string> SpecialtyCodes { get; init; } = [];
    /// <summary>Texte public de la fiche.</summary>
    public string? Bio { get; init; }
}
