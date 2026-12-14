using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Domain.Accounts;

/// <summary>
/// Couverture maladie déclarée par un patient (CMU ou assurance, RG-006). Déclarative au MVP : <see cref="Verified"/> vaut toujours <see langword="false"/>.
/// Table transverse au patient, sous RLS par <c>app.patient_id</c> (D6).
/// </summary>
public sealed class Coverage : IPatientScoped
{
    /// <summary>Nature <c>cmu</c>.</summary>
    public const string Cmu = "cmu";

    /// <summary>Nature <c>insurance</c>.</summary>
    public const string Insurance = "insurance";

    /// <summary>Identifiant de la couverture.</summary>
    public Guid Id { get; private set; }

    /// <summary>Patient concerné.</summary>
    public Guid PatientId { get; private set; }

    /// <summary>Nature : <see cref="Cmu"/> ou <see cref="Insurance"/>.</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Numéro de la carte ou du contrat.</summary>
    public string Number { get; private set; } = string.Empty;

    /// <summary>Code de l'assureur (assurance).</summary>
    public string? InsurerCode { get; private set; }

    /// <summary>Date de fin de validité déclarée.</summary>
    public DateOnly? ValidTo { get; private set; }

    /// <summary>Toujours <see langword="false"/> au MVP (RG-006).</summary>
    public bool Verified => false;

    private Coverage()
    {
    }

    /// <summary>Crée une couverture déclarative ; la nature doit être <c>cmu</c> ou <c>insurance</c> et le numéro renseigné.</summary>
    public static Result<Coverage> Create(Guid patientId, string? kind, string? number, string? insurerCode, DateOnly? validTo)
    {
        var normalisedKind = kind?.Trim().ToLowerInvariant();
        if (normalisedKind is not (Cmu or Insurance))
            return Result.Failure<Coverage>(PatientErrors.InvalidCoverage("The coverage kind must be 'cmu' or 'insurance'."));

        if (string.IsNullOrWhiteSpace(number))
            return Result.Failure<Coverage>(PatientErrors.InvalidCoverage("The coverage number is required."));

        return Result.Success(new Coverage
        {
            Id = Guid.NewGuid(),
            PatientId = patientId,
            Kind = normalisedKind,
            Number = number.Trim(),
            InsurerCode = string.IsNullOrWhiteSpace(insurerCode) ? null : insurerCode.Trim(),
            ValidTo = validTo
        });
    }
}
