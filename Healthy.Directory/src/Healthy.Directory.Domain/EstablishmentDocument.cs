using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Domain;

/// <summary>
/// Projection de <c>compliance.verification-document-added</c> pour un établissement (RG-012, D4) : seule la présence d'un justificatif d'un type donné
/// est connue (identifiant et type), ni nom de fichier ni emplacement. Son identifiant est celui du justificatif.
/// </summary>
public sealed class EstablishmentDocument : Entity, IEstablishmentScoped
{
    /// <summary>Type de justificatif exigé pour soumettre un établissement (RG-012).</summary>
    public const string AuthorisationKind = "establishment_authorisation";

    private EstablishmentDocument()
    {
    }

    private EstablishmentDocument(Guid documentId) : base(documentId)
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Type de justificatif (<c>establishment_authorisation</c>…).</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Crée la projection d'un justificatif déposé.</summary>
    public static EstablishmentDocument Create(Guid documentId, Guid establishmentId, string kind) => new(documentId)
    {
        EstablishmentId = establishmentId,
        Kind = kind
    };
}
