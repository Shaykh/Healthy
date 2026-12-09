namespace Healthy.Staff.Domain;

/// <summary>
/// Projection d'un justificatif de professionnel, reçue par <c>compliance.verification-document-added</c> (RG-010) : seule la présence d'un justificatif d'un
/// type donné est conservée (ni nom de fichier ni emplacement). Son identifiant est celui du justificatif.
/// </summary>
public sealed class ProfessionalDocument
{
    private ProfessionalDocument()
    {
    }

    /// <summary>Identifiant du justificatif.</summary>
    public Guid Id { get; private set; }

    /// <summary>Professionnel propriétaire.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Type (<see cref="DocumentKinds"/>).</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Crée la projection d'un justificatif.</summary>
    public static ProfessionalDocument Create(Guid id, Guid professionalId, string kind) => new() { Id = id, ProfessionalId = professionalId, Kind = kind };
}
