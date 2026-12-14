using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Events;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Domain.Aggregates;

/// <summary>
/// Racine d'agrégat représentant un patient.
/// </summary>
public sealed class Patient : AggregateRoot
{
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public DateOnly DateOfBirth { get; private set; }
    public string? Email { get; private set; }
    public string? PhoneNumber { get; private set; }
    public string PatientNumber { get; private set; } = string.Empty;
    public DateTimeOffset LastActivityDate { get; private set; }

    /// <summary>Sexe déclaré (RG-005) ; valeur libre du contrat (<c>female</c>, <c>male</c>...).</summary>
    public string? Gender { get; private set; }

    /// <summary>Adresse postale.</summary>
    public string? Address { get; private set; }

    /// <summary>Code de la commune (référentiel de Directory).</summary>
    public string? CommuneCode { get; private set; }

    /// <summary>Nom du contact d'urgence.</summary>
    public string? EmergencyContactName { get; private set; }

    /// <summary>Téléphone du contact d'urgence.</summary>
    public string? EmergencyContactPhone { get; private set; }

    /// <summary>Identifiant Keycloak (<c>sub</c>) du compte ; <see langword="null"/> pour une personne à charge ou un patient hérité (D6).</summary>
    public string? KeycloakUserId { get; private set; }

    /// <summary>Statut du compte (D6, D10).</summary>
    public PatientStatus Status { get; private set; } = PatientStatus.Active;

    /// <summary>Date (UTC) de la demande de suppression en cours (RG-007).</summary>
    public DateTime? DeletionRequestedAt { get; private set; }

    /// <summary>Date (UTC) d'effet de la suppression en cours.</summary>
    public DateTime? DeletionEffectiveAt { get; private set; }

    /// <summary>Date (UTC) de la dernière annulation d'une demande de suppression par reconnexion (D10) ; <see langword="null"/> si aucune. Alimente le bandeau « suppression annulée ».</summary>
    public DateTime? DeletionCancelledAt { get; private set; }

    /// <summary>Âge minimal pour ouvrir un compte (RG-003).</summary>
    public const int AdultAge = 18;

    // EF Core requires a parameterless constructor
    private Patient()
    {
    }

    private Patient(
        Guid id,
        string firstName,
        string lastName,
        DateOnly dateOfBirth,
        string patientNumber,
        string? email = null,
        string? phoneNumber = null)
    {
        Id = id;
        FirstName = firstName;
        LastName = lastName;
        DateOfBirth = dateOfBirth;
        PatientNumber = patientNumber;
        Email = email;
        PhoneNumber = phoneNumber;
    }

    /// <summary>
    /// Crée un patient.
    /// </summary>
    /// <param name="firstName">Prénom.</param>
    /// <param name="lastName">Nom de famille.</param>
    /// <param name="dateOfBirth">Date de naissance.</param>
    /// <param name="patientNumber">Numéro de patient (par exemple PAT-AAAA-NNNNN).</param>
    /// <param name="email">Adresse e-mail (facultative).</param>
    /// <param name="phoneNumber">Numéro de téléphone (facultatif).</param>
    public static Result<Patient> Create(
        string firstName,
        string lastName,
        DateOnly dateOfBirth,
        string patientNumber,
        string? email = null,
        string? phoneNumber = null)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            return Result.Failure<Patient>(Error.Validation("First name is required."));

        if (string.IsNullOrWhiteSpace(lastName))
            return Result.Failure<Patient>(Error.Validation("Last name is required."));

        if (string.IsNullOrWhiteSpace(patientNumber))
            return Result.Failure<Patient>(Error.Validation("Patient number is required."));

        var patient = new Patient(
            Guid.NewGuid(),
            firstName.Trim(),
            lastName.Trim(),
            dateOfBirth,
            patientNumber.Trim(),
            email?.Trim(),
            phoneNumber?.Trim());

        patient.RaiseDomainEvent(new PatientCreatedEvent(
            patient.Id,
            patient.FirstName,
            patient.LastName,
            patient.DateOfBirth,
            patient.Email,
            patient.PhoneNumber));
        patient.UpdateLastActivityDate();

        return Result.Success(patient);
    }

    /// <summary>
    /// Met à jour les informations du patient.
    /// </summary>
    public Result Update(
        string firstName,
        string lastName,
        DateOnly dateOfBirth,
        string? email = null,
        string? phoneNumber = null)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            return Result.Failure(Error.Validation("First name is required."));

        if (string.IsNullOrWhiteSpace(lastName))
            return Result.Failure(Error.Validation("Last name is required."));

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        DateOfBirth = dateOfBirth;
        Email = email?.Trim();
        PhoneNumber = phoneNumber?.Trim();

        RaiseDomainEvent(new PatientUpdatedEvent(
            Id,
            FirstName,
            LastName,
            DateOfBirth,
            Email,
            PhoneNumber));
        UpdateLastActivityDate();
        return Result.Success();
    }

    /// <summary>
    /// Inscrit le titulaire d'un compte (premier <c>updateMyPatientProfile</c>, D6) : le téléphone vient du compte d'identité. Refus <c>patient.underage</c> sous 18 ans (RG-003).
    /// Aucun événement de domaine n'est levé : le gestionnaire publie <c>patient.registered</c> par l'outbox.
    /// </summary>
    public static Result<Patient> Register(
        string keycloakUserId,
        string phone,
        PatientDetails details,
        string patientNumber,
        DateOnly today,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(keycloakUserId))
            return Result.Failure<Patient>(Error.Validation("The identity subject is required."));

        if (!PhoneNumbers.IsValid(phone))
            return Result.Failure<Patient>(PatientErrors.InvalidPhone);

        var patient = new Patient { Id = Guid.NewGuid(), PatientNumber = patientNumber, KeycloakUserId = keycloakUserId, PhoneNumber = phone };
        var applied = patient.ApplyDetails(details, requireAdult: true, today);
        if (applied.IsFailure)
            return Result.Failure<Patient>(applied.Error);

        patient.CreatedAt = now;
        patient.UpdatedAt = now;
        patient.LastActivityDate = new DateTimeOffset(now, TimeSpan.Zero);
        return Result.Success(patient);
    }

    /// <summary>Crée une personne à charge, sans compte ni téléphone (D3 : toujours une nouvelle personne). Un mineur est accepté.</summary>
    public static Result<Patient> CreateDependent(PatientDetails details, string patientNumber, DateTime now)
    {
        var patient = new Patient { Id = Guid.NewGuid(), PatientNumber = patientNumber };
        var applied = patient.ApplyDetails(details, requireAdult: false, DateOnly.FromDateTime(now));
        if (applied.IsFailure)
            return Result.Failure<Patient>(applied.Error);

        patient.CreatedAt = now;
        patient.UpdatedAt = now;
        patient.LastActivityDate = new DateTimeOffset(now, TimeSpan.Zero);
        return Result.Success(patient);
    }

    /// <summary>
    /// Met à jour le profil depuis <c>updateMyPatientProfile</c> ou <c>updateDependent</c> (le téléphone n'est jamais modifié ici, D6) et renvoie les <b>noms</b> des champs modifiés.
    /// </summary>
    /// <param name="details">Nouvelles valeurs.</param>
    /// <param name="requireAdult">Vrai pour le titulaire d'un compte (RG-003).</param>
    /// <param name="today">Date du jour (horloge injectée).</param>
    public Result<IReadOnlyList<string>> UpdateProfile(PatientDetails details, bool requireAdult, DateOnly today)
    {
        var before = Snapshot();
        var applied = ApplyDetails(details, requireAdult, today);
        if (applied.IsFailure)
            return Result.Failure<IReadOnlyList<string>>(applied.Error);

        var after = Snapshot();
        IReadOnlyList<string> changed = after.Where(pair => before[pair.Key] != pair.Value).Select(pair => pair.Key).ToList();
        UpdateLastActivityDate();
        return Result.Success(changed);
    }

    /// <summary>
    /// Champs manquants pour réserver (RG-005) : <c>firstName</c>, <c>lastName</c>, <c>dateOfBirth</c> et <c>gender</c> ; vide quand le profil est complet.
    /// </summary>
    public IReadOnlyList<string> MissingFields()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(FirstName))
            missing.Add("firstName");
        if (string.IsNullOrWhiteSpace(LastName))
            missing.Add("lastName");
        if (DateOfBirth == default)
            missing.Add("dateOfBirth");
        if (string.IsNullOrWhiteSpace(Gender))
            missing.Add("gender");
        return missing;
    }

    /// <summary>Indique si la personne a moins de 18 ans à la date donnée (RG-003).</summary>
    public bool IsMinor(DateOnly today) => !IsAdultOn(DateOfBirth, today);

    /// <summary>Demande la suppression du compte (RG-007, D10) : statut <c>deletion_pending</c>, effet à +30 jours ; refus <c>patient.deletion_already_requested</c> si une demande est en cours.</summary>
    public Result RequestDeletion(DateTime now)
    {
        if (Status != PatientStatus.Active)
            return Result.Failure(PatientErrors.DeletionAlreadyRequested);

        Status = PatientStatus.DeletionPending;
        DeletionRequestedAt = now;
        DeletionEffectiveAt = now + DeletionRequest.Delay;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Annule la demande de suppression en cours (reconnexion, D10) ; sans effet si aucune demande n'est en cours.</summary>
    public void CancelDeletion(DateTime now)
    {
        if (Status != PatientStatus.DeletionPending)
            return;

        Status = PatientStatus.Active;
        DeletionRequestedAt = null;
        DeletionEffectiveAt = null;
        DeletionCancelledAt = now;
        UpdatedAt = now;
    }

    /// <summary>
    /// Anonymise les données administratives à l'échéance (RG-007, D10) : nom, prénom, téléphone, e-mail, adresse, commune et contact d'urgence effacés, date de naissance réduite à
    /// l'année (1er janvier), compte d'identité délié, statut <c>deleted</c>. Idempotente.
    /// </summary>
    public void Anonymise(DateTime now)
    {
        FirstName = "Anonymised";
        LastName = "Anonymised";
        DateOfBirth = new DateOnly(DateOfBirth.Year, 1, 1);
        Email = null;
        PhoneNumber = null;
        Address = null;
        CommuneCode = null;
        EmergencyContactName = null;
        EmergencyContactPhone = null;
        KeycloakUserId = null;
        Status = PatientStatus.Deleted;
        DeletionRequestedAt = null;
        DeletionEffectiveAt = null;
        DeletionCancelledAt = null;
        UpdatedAt = now;
    }

    /// <summary>Change le téléphone du compte (support, US-018) et renvoie l'ancien numéro ; le nouveau doit être un numéro E.164 ivoirien (RG-001).</summary>
    public Result<string> ChangePhone(string newPhone, DateTime now)
    {
        if (!PhoneNumbers.IsValid(newPhone))
            return Result.Failure<string>(PatientErrors.InvalidPhone);

        var old = PhoneNumber ?? string.Empty;
        PhoneNumber = newPhone;
        UpdatedAt = now;
        return Result.Success(old);
    }

    private Result ApplyDetails(PatientDetails details, bool requireAdult, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(details.FirstName))
            return Result.Failure(Error.Validation("First name is required."));

        if (string.IsNullOrWhiteSpace(details.LastName))
            return Result.Failure(Error.Validation("Last name is required."));

        if (details.DateOfBirth == default || details.DateOfBirth > today)
            return Result.Failure(Error.Validation("A valid date of birth is required."));

        if (requireAdult && !IsAdultOn(details.DateOfBirth, today))
            return Result.Failure(PatientErrors.Underage);

        FirstName = details.FirstName.Trim();
        LastName = details.LastName.Trim();
        DateOfBirth = details.DateOfBirth;
        Gender = Clean(details.Gender);
        Email = Clean(details.Email);
        Address = Clean(details.Address);
        CommuneCode = Clean(details.CommuneCode);
        EmergencyContactName = Clean(details.EmergencyContactName);
        EmergencyContactPhone = Clean(details.EmergencyContactPhone);
        return Result.Success();
    }

    private Dictionary<string, string?> Snapshot() => new()
    {
        ["firstName"] = FirstName,
        ["lastName"] = LastName,
        ["dateOfBirth"] = DateOfBirth.ToString("O"),
        ["gender"] = Gender,
        ["email"] = Email,
        ["address"] = Address,
        ["communeCode"] = CommuneCode,
        ["emergencyContact"] = $"{EmergencyContactName}|{EmergencyContactPhone}"
    };

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool IsAdultOn(DateOnly dateOfBirth, DateOnly today) => dateOfBirth.AddYears(AdultAge) <= today;

    public void UpdateLastActivityDate()
    {
        LastActivityDate = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Obtient le nom complet du patient (prénom puis nom).
    /// </summary>
    public string FullName => $"{FirstName} {LastName}".Trim();
}

/// <summary>Valeurs de profil d'un patient (<c>PatientProfileInput</c> et <c>DependentInput</c> du contrat).</summary>
public sealed record PatientDetails(
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? Gender = null,
    string? Email = null,
    string? Address = null,
    string? CommuneCode = null,
    string? EmergencyContactName = null,
    string? EmergencyContactPhone = null);
