using Healthy.Patient.Application.Accounts;

namespace Healthy.Patient.Api.Contracts;

/// <summary>Corps de <c>updateMyPatientProfile</c> (<c>PatientProfileInput</c> du contrat) ; <paramref name="Phone"/> est ignoré (le téléphone est celui du compte, D6).</summary>
public sealed record PatientProfileRequest(
    string? FirstName,
    string? LastName,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Phone,
    string? Email,
    string? CommuneCode,
    string? Address,
    EmergencyContactDto? EmergencyContact,
    IReadOnlyList<CoverageDto>? Coverages);

/// <summary>Corps de <c>addDependent</c> et <c>updateDependent</c> (<c>DependentInput</c> du contrat).</summary>
public sealed record DependentRequest(
    string? FirstName,
    string? LastName,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Relationship,
    bool LegalRepresentative);

/// <summary>Corps de <c>addDependentGuardian</c> (<c>DependentGuardianInput</c> du contrat).</summary>
public sealed record DependentGuardianRequest(string? Phone, bool LegalRepresentative);

/// <summary>Corps de <c>supportChangePatientPhone</c> (<c>PhoneChangeInput</c> du contrat).</summary>
public sealed record PhoneChangeRequest(string? NewPhone, string? IdentityCheck);

/// <summary>Corps de <c>addFavorite</c> (<c>FavoriteInput</c> du contrat).</summary>
public sealed record FavoriteRequest(Guid? TargetId, string? TargetKind);
