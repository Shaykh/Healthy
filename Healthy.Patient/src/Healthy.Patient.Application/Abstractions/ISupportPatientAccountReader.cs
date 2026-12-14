namespace Healthy.Patient.Application.Abstractions;

/// <summary>
/// Lecture des comptes patients pour le support (D9, RG-019) par la vue en lecture seule <c>support_patient_accounts</c> : identité, téléphone, statut, nombre de proches et date d'inscription.
/// Aucune couverture, aucun proche nominatif, aucune adresse. Le téléphone est masqué par l'application, jamais renvoyé en clair.
/// </summary>
public interface ISupportPatientAccountReader
{
    /// <summary>Compte d'identifiant <paramref name="patientId"/>, ou <see langword="null"/>.</summary>
    Task<SupportAccountRow?> FindAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Comptes dont le téléphone est <b>exactement</b> <paramref name="phone"/> (aucun résultat partiel), page demandée et nombre total.</summary>
    Task<(IReadOnlyList<SupportAccountRow> Items, int TotalCount)> SearchByPhoneAsync(string phone, int page, int pageSize, CancellationToken cancellationToken = default);
}

/// <summary>Ligne de la vue <c>support_patient_accounts</c>.</summary>
/// <param name="PatientId">Identifiant du patient.</param>
/// <param name="FirstName">Prénom.</param>
/// <param name="LastName">Nom.</param>
/// <param name="DateOfBirth">Date de naissance.</param>
/// <param name="PhoneNumber">Téléphone en clair (à masquer avant toute sortie).</param>
/// <param name="Status">Statut stocké (<c>Active</c>, <c>DeletionPending</c>).</param>
/// <param name="DependentsCount">Nombre de proches.</param>
/// <param name="RegisteredAt">Date d'inscription.</param>
public sealed record SupportAccountRow(
    Guid PatientId,
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? PhoneNumber,
    string Status,
    int DependentsCount,
    DateTime RegisteredAt);
