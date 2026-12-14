using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Domain.Accounts;

/// <summary>
/// Lien de responsabilité entre un patient et une personne à sa charge (RG-004) : le <see cref="GuardianPatientId"/> est représentant légal ou aidant du
/// <see cref="DependentPatientId"/>. Une personne a au plus <see cref="MaxGuardians"/> responsables. Sous RLS par <c>app.patient_id</c> (le responsable ou la personne, D6).
/// </summary>
public sealed class Dependency
{
    /// <summary>Nombre maximal de responsables d'une personne à charge (RG-004).</summary>
    public const int MaxGuardians = 2;

    /// <summary>Valeur de <c>GuardianKind</c> d'un représentant légal.</summary>
    public const string LegalRepresentativeKind = "legal_representative";

    /// <summary>Valeur de <c>GuardianKind</c> d'un aidant.</summary>
    public const string CaregiverKind = "caregiver";

    /// <summary>Identifiant du lien.</summary>
    public Guid Id { get; private set; }

    /// <summary>Responsable.</summary>
    public Guid GuardianPatientId { get; private set; }

    /// <summary>Personne à charge.</summary>
    public Guid DependentPatientId { get; private set; }

    /// <summary>Nature du lien (parent, conjoint, enfant...).</summary>
    public string Relationship { get; private set; } = string.Empty;

    /// <summary>Vrai pour un représentant légal, faux pour un aidant.</summary>
    public bool LegalRepresentative { get; private set; }

    /// <summary>Date (UTC) de création du lien.</summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary><c>legal_representative</c> ou <c>caregiver</c> (équivaut à <see cref="LegalRepresentative"/>).</summary>
    public string GuardianKind => KindOf(LegalRepresentative);

    private Dependency()
    {
    }

    /// <summary>Crée un lien ; la nature du lien est obligatoire.</summary>
    public static Result<Dependency> Create(Guid guardianPatientId, Guid dependentPatientId, string? relationship, bool legalRepresentative, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(relationship))
            return Result.Failure<Dependency>(Error.Validation("A relationship is required."));

        return Result.Success(new Dependency
        {
            Id = Guid.NewGuid(),
            GuardianPatientId = guardianPatientId,
            DependentPatientId = dependentPatientId,
            Relationship = relationship.Trim(),
            LegalRepresentative = legalRepresentative,
            CreatedAt = now
        });
    }

    /// <summary>Modifie la nature du lien.</summary>
    public void Update(string relationship, bool legalRepresentative)
    {
        Relationship = relationship.Trim();
        LegalRepresentative = legalRepresentative;
    }

    /// <summary>Valeur de <c>GuardianKind</c> pour un représentant légal (<see langword="true"/>) ou un aidant.</summary>
    public static string KindOf(bool legalRepresentative) => legalRepresentative ? LegalRepresentativeKind : CaregiverKind;
}
