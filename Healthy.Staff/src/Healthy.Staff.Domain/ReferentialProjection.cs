namespace Healthy.Staff.Domain;

/// <summary>
/// Projection locale d'une entrée de référentiel de Directory (<c>specialties</c>, <c>professions</c>), reçue par <c>directory.referential-changed</c> (D15) :
/// valide les codes d'un profil et sait si une profession exige l'inscription à un Ordre (RG-010). Table transverse, données publiques.
/// </summary>
public sealed class ReferentialProjection
{
    /// <summary>Genre des professions.</summary>
    public const string ProfessionsKind = "professions";

    /// <summary>Genre des spécialités.</summary>
    public const string SpecialtiesKind = "specialties";

    private ReferentialProjection()
    {
    }

    /// <summary>Genre (<see cref="ProfessionsKind"/> ou <see cref="SpecialtiesKind"/>).</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Code de l'entrée.</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>L'entrée est proposée (une entrée désactivée reste lisible par les profils qui la portent).</summary>
    public bool Active { get; private set; }

    /// <summary>Professions seulement : inscription à un Ordre exigée.</summary>
    public bool RequiresOrderRegistration { get; private set; }

    /// <summary>Instant de la dernière mise à jour (UTC) : un événement plus ancien est ignoré.</summary>
    public DateTime UpdatedAt { get; private set; }

    /// <summary>Crée une entrée.</summary>
    public static ReferentialProjection Create(string kind, string code, bool active, bool requiresOrderRegistration, DateTime at) => new()
    {
        Kind = kind,
        Code = code,
        Active = active,
        RequiresOrderRegistration = requiresOrderRegistration,
        UpdatedAt = at
    };

    /// <summary>Applique un nouvel état ; un événement plus ancien que l'état courant est ignoré (livraison dans le désordre).</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(bool active, bool requiresOrderRegistration, DateTime at)
    {
        if (at < UpdatedAt)
            return false;

        Active = active;
        RequiresOrderRegistration = requiresOrderRegistration;
        UpdatedAt = at;
        return true;
    }
}
