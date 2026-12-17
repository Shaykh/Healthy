using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Domain.Favorites;

/// <summary>Natures de cible d'un favori (contrat <c>FavoriteInput</c>) : listes fermées, communes à la projection <c>directory_listings</c>.</summary>
public static class FavoriteKinds
{
    /// <summary>Un professionnel de santé.</summary>
    public const string Professional = "professional";

    /// <summary>Un établissement.</summary>
    public const string Establishment = "establishment";

    /// <summary>Indique si <paramref name="kind"/> est une nature connue (comparaison exacte, minuscules).</summary>
    public static bool IsKnown(string? kind) => kind is Professional or Establishment;
}

/// <summary>
/// Favori d'un patient (US-027, RG-028, D8) : un professionnel ou un établissement de l'annuaire. Unique par (patient, nature, cible), 50 au plus par patient.
/// Table sous RLS par <c>app.patient_id</c> (comme <c>Coverages</c>). Le nom et la disponibilité ne sont pas stockés ici : ils viennent de la projection <see cref="DirectoryListing"/>.
/// </summary>
public sealed class Favorite : IPatientScoped
{
    /// <summary>Nombre maximal de favoris par patient (RG-028).</summary>
    public const int MaxPerPatient = 50;

    /// <summary>Identifiant du favori.</summary>
    public Guid Id { get; private set; }

    /// <summary>Patient propriétaire.</summary>
    public Guid PatientId { get; private set; }

    /// <summary>Nature de la cible : <see cref="FavoriteKinds.Professional"/> ou <see cref="FavoriteKinds.Establishment"/>.</summary>
    public string TargetKind { get; private set; } = string.Empty;

    /// <summary>Identifiant du professionnel ou de l'établissement dans l'annuaire.</summary>
    public Guid TargetId { get; private set; }

    /// <summary>Date d'ajout (UTC).</summary>
    public DateTime CreatedAt { get; private set; }

    private Favorite()
    {
    }

    /// <summary>Crée un favori ; la nature doit être connue et la cible renseignée.</summary>
    public static Result<Favorite> Create(Guid patientId, string? kind, Guid targetId, DateTime now)
    {
        if (!FavoriteKinds.IsKnown(kind))
            return Result.Failure<Favorite>(Error.Validation("The favorite target kind must be 'professional' or 'establishment'."));

        if (patientId == Guid.Empty || targetId == Guid.Empty)
            return Result.Failure<Favorite>(Error.Validation("The favorite target is required."));

        return Result.Success(new Favorite { Id = Guid.NewGuid(), PatientId = patientId, TargetKind = kind!, TargetId = targetId, CreatedAt = now });
    }
}
