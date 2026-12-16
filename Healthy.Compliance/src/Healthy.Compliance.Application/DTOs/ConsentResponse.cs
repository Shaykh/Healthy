using Healthy.Compliance.Domain.Entities;

namespace Healthy.Compliance.Application.DTOs;

/// <summary>Consentement tel que le contrat l'expose (<c>Consent</c>).</summary>
public sealed record ConsentResponse
{
    /// <summary>Identifiant du consentement.</summary>
    public Guid Id { get; init; }
    /// <summary>Patient concerné.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Nature.</summary>
    public string Kind { get; init; } = string.Empty;
    /// <summary>Version du texte accepté.</summary>
    public string Version { get; init; } = string.Empty;
    /// <summary>Date (UTC) de l'octroi.</summary>
    public DateTime GrantedAt { get; init; }
    /// <summary>Patient qui a accordé le consentement.</summary>
    public Guid GrantedByPatientId { get; init; }
    /// <summary>Date (UTC) du retrait, absente si le consentement est actif.</summary>
    public DateTime? RevokedAt { get; init; }

    /// <summary>Projette l'entité.</summary>
    public static ConsentResponse From(Consent consent) => new()
    {
        Id = consent.Id,
        PatientId = consent.PatientId,
        Kind = consent.Kind,
        Version = consent.Version,
        GrantedAt = consent.GrantedAt,
        GrantedByPatientId = consent.GrantedByPatientId,
        RevokedAt = consent.RevokedAt
    };
}
