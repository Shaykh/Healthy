namespace Healthy.Patient.Domain.Accounts;

/// <summary>Responsable d'une personne à charge tel qu'affiché à un autre responsable (EVO-13-001) : minimisation, ni téléphone ni identifiant de compte.</summary>
/// <param name="FirstName">Prénom.</param>
/// <param name="LastName">Nom.</param>
/// <param name="LegalRepresentative">Vrai pour un représentant légal, faux pour un aidant.</param>
/// <param name="IsSelf">Vrai quand ce responsable est l'appelant.</param>
public sealed record DependentGuardianView(string FirstName, string LastName, bool LegalRepresentative, bool IsSelf);
