using Healthy.Compliance.Domain.Entities;

namespace Healthy.Compliance.Application.DTOs;

/// <summary>Justificatif tel que le contrat l'expose (<c>Document</c>) : métadonnées seulement, jamais l'emplacement du fichier.</summary>
public sealed record DocumentResponse
{
    /// <summary>Identifiant du justificatif.</summary>
    public Guid Id { get; init; }
    /// <summary>Type de justificatif.</summary>
    public string Kind { get; init; } = string.Empty;
    /// <summary>Nature du dossier.</summary>
    public string SubjectKind { get; init; } = string.Empty;
    /// <summary>Identifiant du dossier.</summary>
    public Guid SubjectId { get; init; }
    /// <summary>Nom de fichier assaini.</summary>
    public string FileName { get; init; } = string.Empty;
    /// <summary>Taille en octets.</summary>
    public long SizeBytes { get; init; }
    /// <summary>Date (UTC) du dépôt.</summary>
    public DateTime UploadedAt { get; init; }

    /// <summary>Projette l'entité.</summary>
    public static DocumentResponse From(VerificationDocument document) => new()
    {
        Id = document.Id,
        Kind = document.Kind,
        SubjectKind = document.SubjectKind,
        SubjectId = document.SubjectId,
        FileName = document.FileName,
        SizeBytes = document.SizeBytes,
        UploadedAt = document.UploadedAt
    };
}
