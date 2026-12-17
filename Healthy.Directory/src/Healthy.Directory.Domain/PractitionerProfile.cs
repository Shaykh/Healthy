namespace Healthy.Directory.Domain;

/// <summary>
/// Attributs publics d'un praticien, projection de <c>staff.professional-profile-changed</c> (itération 14, D4) : nom affiché, genre, profession, spécialités, bio.
/// Table transverse et publique (un praticien exerce dans plusieurs établissements ; aucune adresse e-mail ni téléphone). L'événement porte l'état complet : un événement plus
/// ancien que l'état courant est ignoré.
/// </summary>
public sealed class PractitionerProfile
{
    private PractitionerProfile()
    {
    }

    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Nom affiché (prénom et nom).</summary>
    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>Genre : <c>female</c> ou <c>male</c>, ou <see langword="null"/>.</summary>
    public string? Gender { get; private set; }

    /// <summary>Code de la profession.</summary>
    public string? Profession { get; private set; }

    /// <summary>Codes des spécialités.</summary>
    public string[] SpecialtyCodes { get; private set; } = [];

    /// <summary>Texte public de la fiche.</summary>
    public string? Bio { get; private set; }

    /// <summary>Instant (UTC) de l'événement qui a produit l'état courant.</summary>
    public DateTime UpdatedAt { get; private set; }

    /// <summary>Crée le profil d'un praticien.</summary>
    public static PractitionerProfile Create(Guid professionalId, string displayName, string? gender, string? profession, IEnumerable<string> specialtyCodes, string? bio, DateTime occurredAt) =>
        new()
        {
            ProfessionalId = professionalId,
            DisplayName = displayName,
            Gender = gender,
            Profession = profession,
            SpecialtyCodes = specialtyCodes.ToArray(),
            Bio = bio,
            UpdatedAt = occurredAt
        };

    /// <summary>Applique un nouvel état ; un événement plus ancien est ignoré.</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(string displayName, string? gender, string? profession, IEnumerable<string> specialtyCodes, string? bio, DateTime occurredAt)
    {
        if (occurredAt < UpdatedAt)
            return false;

        DisplayName = displayName;
        Gender = gender;
        Profession = profession;
        SpecialtyCodes = specialtyCodes.ToArray();
        Bio = bio;
        UpdatedAt = occurredAt;
        return true;
    }
}
