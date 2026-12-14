using FluentValidation;
using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;

namespace Healthy.Patient.Application.Commands.SupportChangePatientPhone;

/// <summary>Change le numéro d'un compte patient après vérification d'identité (<c>supportChangePatientPhone</c>, POL-193, US-018, RG-080).</summary>
public sealed record SupportChangePatientPhoneCommand(Guid PatientId, string NewPhone, string IdentityCheck) : ICommand<Result<PatientProfileResponse>>;

/// <summary>Validateur de <see cref="SupportChangePatientPhoneCommand"/>.</summary>
public sealed class SupportChangePatientPhoneCommandValidator : AbstractValidator<SupportChangePatientPhoneCommand>
{
    public SupportChangePatientPhoneCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.NewPhone).NotEmpty().Must(PhoneNumbers.IsValid).WithErrorCode("patient.invalid_phone").WithMessage("The phone number must be a Côte d'Ivoire number in E.164 format.");
        RuleFor(x => x.IdentityCheck).NotEmpty().MaximumLength(500);
    }
}

/// <summary>
/// Refus <c>409</c> <c>patient.phone_already_used</c> si le nouveau numéro est celui d'un autre compte actif (US-018 critère 3). Met à jour le téléphone, publie <c>patient.phone-changed</c>
/// (consommé par la synchronisation Keycloak, qui change le nom d'utilisateur et révoque les sessions, et par Notification, qui prévient les deux numéros) et
/// <c>patient.admin-action-recorded</c> (<c>support-change-phone</c>, <c>identityCheck</c> en motif), dans la même transaction. La réponse ne porte que les données administratives (téléphone masqué).
/// </summary>
public sealed class SupportChangePatientPhoneCommandHandler(
    IPatientAccountRepository accounts,
    ICurrentUser user,
    IPatientSystemAccess systemAccess,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SupportChangePatientPhoneCommand, Result<PatientProfileResponse>>
{
    public async Task<Result<PatientProfileResponse>> HandleAsync(SupportChangePatientPhoneCommand command, CancellationToken cancellationToken)
    {
        // Le support n'a pas de contexte patient : accès système borné à ce traitement (motif nommé, RLS de Patients).
        using var systemScope = systemAccess.Begin(PatientSystemReason.SupportPhoneChange);
        var patient = await accounts.FindAsync(command.PatientId, cancellationToken);
        if (patient is null || patient.KeycloakUserId is null)
            return Result.Failure<PatientProfileResponse>(Error.NotFound("patient.not_found", "Patient", command.PatientId));

        if (await accounts.IsPhoneUsedByAnotherActiveAccountAsync(command.NewPhone, patient.Id, cancellationToken))
            return Result.Failure<PatientProfileResponse>(PatientErrors.PhoneAlreadyUsed);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var changed = patient.ChangePhone(command.NewPhone, now);
        if (changed.IsFailure)
            return Result.Failure<PatientProfileResponse>(changed.Error);

        await outboxWriter.EnqueueAsync(
            "patient.phone-changed",
            new PatientPhoneChangedIntegrationEvent { PatientId = patient.Id, OldPhone = changed.Value, NewPhone = command.NewPhone, ChangedAt = now, OccurredOn = now },
            cancellationToken);
        await outboxWriter.EnqueueAsync(
            PatientAdminAuditEvents.RoutingKey,
            PatientAdminAuditEvents.Create(user, "support-change-phone", patient.Id.ToString(), command.IdentityCheck, now),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var profile = patient.ToProfile([]);
        return Result.Success(profile with
        {
            Phone = PhoneNumbers.Mask(patient.PhoneNumber),
            Email = null,
            Address = null,
            CommuneCode = null,
            EmergencyContact = null
        });
    }
}
