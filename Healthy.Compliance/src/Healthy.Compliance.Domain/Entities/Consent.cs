using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Domain.Entities;

/// <summary>
/// Consentement d'un patient (D4, RG-009) pour une version précise d'un texte. Le retrait <b>conserve la ligne</b> (preuve et historique) ; le rétablissement
/// crée une nouvelle ligne. Les consentements sont conservés après la suppression du compte (<c>patient.account-deleted</c> : aucune action, RG-007).
/// Aucune donnée de santé : ce n'est pas un contenu médical.
/// </summary>
public sealed class Consent : AggregateRoot
{
    private Consent()
    {
    }

    /// <summary>Patient concerné.</summary>
    public Guid PatientId { get; private set; }

    /// <summary>Nature (<see cref="ConsentKinds"/>).</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Version du texte accepté.</summary>
    public string Version { get; private set; } = string.Empty;

    /// <summary>Date (UTC) de l'octroi.</summary>
    public DateTime GrantedAt { get; private set; }

    /// <summary>Patient qui a accordé le consentement (le représentant légal pour une personne à charge, RG-004).</summary>
    public Guid GrantedByPatientId { get; private set; }

    /// <summary>Date (UTC) du retrait, ou <see langword="null"/> si le consentement est actif.</summary>
    public DateTime? RevokedAt { get; private set; }

    /// <summary>Indique si le consentement est actif (non retiré).</summary>
    public bool IsActive => RevokedAt is null;

    /// <summary>Accorde un consentement et lève <see cref="ConsentGrantedEvent"/>.</summary>
    /// <param name="patientId">Patient concerné.</param>
    /// <param name="kind">Nature connue.</param>
    /// <param name="version">Version du texte.</param>
    /// <param name="grantedByPatientId">Patient qui accorde.</param>
    /// <param name="now">Date (UTC) de l'octroi.</param>
    public static Result<Consent> Grant(Guid patientId, string kind, string version, Guid grantedByPatientId, DateTime now)
    {
        if (patientId == Guid.Empty || grantedByPatientId == Guid.Empty || string.IsNullOrWhiteSpace(version))
            return Result.Failure<Consent>(Error.Validation("A consent needs a patient, a granting patient and a version."));
        if (!ConsentKinds.IsKnown(kind))
            return Result.Failure<Consent>(Error.Validation("compliance.unknown_consent_kind", "The consent kind is not supported."));

        var consent = new Consent
        {
            PatientId = patientId,
            Kind = kind,
            Version = version,
            GrantedAt = now,
            GrantedByPatientId = grantedByPatientId
        };
        consent.RaiseDomainEvent(new ConsentGrantedEvent(consent.Id, patientId, kind, version, grantedByPatientId));
        return Result.Success(consent);
    }

    /// <summary>Retire le consentement et lève <see cref="ConsentRevokedEvent"/> ; sans effet (renvoie <see langword="false"/>) s'il est déjà retiré.</summary>
    /// <param name="now">Date (UTC) du retrait.</param>
    public bool Revoke(DateTime now)
    {
        if (RevokedAt is not null)
            return false;

        RevokedAt = now;
        RaiseDomainEvent(new ConsentRevokedEvent(Id, PatientId, Kind, Version, GrantedByPatientId));
        return true;
    }
}
