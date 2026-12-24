using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Aggregates;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Commands.UpdateMyPatientProfile;

/// <summary>
/// Crée ou modifie le profil du patient connecté (<c>updateMyPatientProfile</c>, POL-120, <c>self</c> : clé <c>sub</c> du jeton, D6).
/// <paramref name="AccountPhone"/> est le téléphone du compte lu dans le jeton ; le téléphone du corps de la requête est ignoré. <paramref name="Coverages"/> absent : couvertures inchangées.
/// </summary>
public sealed record UpdateMyPatientProfileCommand(
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? Gender,
    string? Email,
    string? CommuneCode,
    string? Address,
    EmergencyContactDto? EmergencyContact,
    IReadOnlyList<CoverageDto>? Coverages,
    string? AccountPhone,
    string Channel) : ICommand<Result<PatientProfileResponse>>;

/// <summary>Validateur de <see cref="UpdateMyPatientProfileCommand"/> (forme ; les règles métier sont dans le domaine).</summary>
public sealed class UpdateMyPatientProfileCommandValidator : AbstractValidator<UpdateMyPatientProfileCommand>
{
    public UpdateMyPatientProfileCommandValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DateOfBirth).NotEqual(default(DateOnly));
        RuleFor(x => x.Gender).MaximumLength(20);
        RuleFor(x => x.Email).MaximumLength(255).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.CommuneCode).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.EmergencyContact!.Name).MaximumLength(200).When(x => x.EmergencyContact is not null);
        RuleFor(x => x.EmergencyContact!.Phone).MaximumLength(50).When(x => x.EmergencyContact is not null);
        RuleFor(x => x.Coverages).Must(c => c is null || c.Count <= 5).WithMessage("At most 5 coverages are allowed.");
        RuleFor(x => x.Channel).NotEmpty().Must(c => c is "app" or "web" or "secretariat");
    }
}

/// <summary>
/// Premier appel : crée le patient (téléphone repris du compte, <c>patient.underage</c> sous 18 ans, unicité du téléphone parmi les comptes actifs) et publie <c>patient.registered</c> ;
/// appels suivants : met le profil à jour et publie <c>patient.profile-updated</c> avec les <b>noms</b> des champs modifiés (jamais les valeurs). Les couvertures sont déclaratives (RG-006).
/// Les écritures se font sous le contexte du patient (RLS par <c>app.patient_id</c>), même quand le jeton ne porte pas encore le claim <c>patient_id</c>.
/// </summary>
public sealed class UpdateMyPatientProfileCommandHandler(
    IPatientAccountRepository accounts,
    ICurrentUser user,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpdateMyPatientProfileCommand, Result<PatientProfileResponse>>
{
    public async Task<Result<PatientProfileResponse>> HandleAsync(UpdateMyPatientProfileCommand command, CancellationToken cancellationToken)
    {
        if (!user.IsAuthenticated || user.Subject is not { } subject)
            return Result.Failure<PatientProfileResponse>(Error.Unauthenticated("An authenticated patient is required."));

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var details = new PatientDetails(
            command.FirstName, command.LastName, command.DateOfBirth, command.Gender, command.Email, command.Address, command.CommuneCode,
            command.EmergencyContact?.Name, command.EmergencyContact?.Phone);

        var coverages = BuildCoverages(command.Coverages, out var coverageError);
        if (coverageError is not null)
            return Result.Failure<PatientProfileResponse>(coverageError);

        var existing = await accounts.FindByKeycloakUserIdAsync(subject, cancellationToken);
        return existing is null
            ? await RegisterAsync(command, subject, details, coverages, today, now, cancellationToken)
            : await UpdateAsync(existing, details, coverages, today, now, cancellationToken);
    }

    private async Task<Result<PatientProfileResponse>> RegisterAsync(
        UpdateMyPatientProfileCommand command,
        string subject,
        PatientDetails details,
        List<(string Kind, string Number, string? InsurerCode, DateOnly? ValidTo)>? coverages,
        DateOnly today,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var phone = command.AccountPhone ?? string.Empty;
        if (!PhoneNumbers.IsValid(phone))
            return Result.Failure<PatientProfileResponse>(PatientErrors.InvalidPhone);

        var number = await accounts.NextPatientNumberAsync(now.Year, cancellationToken);
        var created = PatientAggregate.Register(subject, phone, details, number, today, now);
        if (created.IsFailure)
            return Result.Failure<PatientProfileResponse>(created.Error);

        var patient = created.Value;
        if (await accounts.IsPhoneUsedByAnotherActiveAccountAsync(phone, patient.Id, cancellationToken))
            return Result.Failure<PatientProfileResponse>(PatientErrors.PhoneAlreadyUsed);

        using (contextAccessor.Use(null, patient.Id))
        {
            await accounts.AddAsync(patient, cancellationToken);
            var declared = ToEntities(patient.Id, coverages);
            if (declared.IsFailure)
                return Result.Failure<PatientProfileResponse>(declared.Error);

            await accounts.ReplaceCoveragesAsync(patient.Id, declared.Value, cancellationToken);
            await outboxWriter.EnqueueAsync(
                "patient.registered",
                new PatientRegisteredIntegrationEvent
                {
                    PatientId = patient.Id,
                    KeycloakUserId = subject,
                    RegisteredAt = now,
                    Channel = command.Channel,
                    Phone = phone,
                    MissingFields = patient.MissingFields(),
                    OccurredOn = now
                },
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success(patient.ToProfile(await accounts.GetCoveragesAsync(patient.Id, cancellationToken)));
        }
    }

    private async Task<Result<PatientProfileResponse>> UpdateAsync(
        PatientAggregate patient,
        PatientDetails details,
        List<(string Kind, string Number, string? InsurerCode, DateOnly? ValidTo)>? coverages,
        DateOnly today,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var updated = patient.UpdateProfile(details, requireAdult: true, today);
        if (updated.IsFailure)
            return Result.Failure<PatientProfileResponse>(updated.Error);

        var changed = updated.Value.ToList();
        using (contextAccessor.Use(null, patient.Id))
        {
            var current = await accounts.GetCoveragesAsync(patient.Id, cancellationToken);
            if (coverages is not null)
            {
                var declared = ToEntities(patient.Id, coverages);
                if (declared.IsFailure)
                    return Result.Failure<PatientProfileResponse>(declared.Error);

                if (!SameCoverages(current, coverages))
                {
                    await accounts.ReplaceCoveragesAsync(patient.Id, declared.Value, cancellationToken);
                    changed.Add("coverages");
                }
            }

            if (changed.Count > 0)
            {
                await outboxWriter.EnqueueAsync(
                    "patient.profile-updated",
                    new PatientProfileUpdatedIntegrationEvent { PatientId = patient.Id, ChangedFields = changed, UpdatedAt = now, MissingFields = patient.MissingFields(), OccurredOn = now },
                    cancellationToken);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success(patient.ToProfile(await accounts.GetCoveragesAsync(patient.Id, cancellationToken)));
        }
    }

    private static List<(string Kind, string Number, string? InsurerCode, DateOnly? ValidTo)>? BuildCoverages(IReadOnlyList<CoverageDto>? coverages, out Error? error)
    {
        error = null;
        return coverages?.Select(c => (c.Kind, c.Number, c.InsurerCode, c.ValidTo)).ToList();
    }

    private static Result<List<Coverage>> ToEntities(Guid patientId, List<(string Kind, string Number, string? InsurerCode, DateOnly? ValidTo)>? coverages)
    {
        var entities = new List<Coverage>();
        foreach (var (kind, number, insurerCode, validTo) in coverages ?? [])
        {
            var created = Coverage.Create(patientId, kind, number, insurerCode, validTo);
            if (created.IsFailure)
                return Result.Failure<List<Coverage>>(created.Error);

            entities.Add(created.Value);
        }

        return Result.Success(entities);
    }

    private static bool SameCoverages(IReadOnlyList<Coverage> current, List<(string Kind, string Number, string? InsurerCode, DateOnly? ValidTo)> declared)
    {
        static string Key(string kind, string number, string? insurer, DateOnly? validTo) =>
            $"{kind.Trim().ToLowerInvariant()}|{number.Trim()}|{insurer?.Trim()}|{validTo:O}";

        var left = current.Select(c => Key(c.Kind, c.Number, c.InsurerCode, c.ValidTo)).Order(StringComparer.Ordinal);
        var right = declared.Select(c => Key(c.Kind, c.Number, c.InsurerCode, c.ValidTo)).Order(StringComparer.Ordinal);
        return left.SequenceEqual(right);
    }
}
