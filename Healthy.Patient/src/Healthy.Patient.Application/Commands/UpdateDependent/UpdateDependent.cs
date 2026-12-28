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

namespace Healthy.Patient.Application.Commands.UpdateDependent;

/// <summary>Modifie une personne à charge (<c>updateDependent</c>, POL-120, <c>self-or-guardian</c>) ; réservé à un représentant légal.</summary>
public sealed record UpdateDependentCommand(
    Guid DependentId,
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? Gender,
    string Relationship,
    bool LegalRepresentative) : ICommand<Result<PatientProfileResponse>>;

/// <summary>Validateur de <see cref="UpdateDependentCommand"/>.</summary>
public sealed class UpdateDependentCommandValidator : AbstractValidator<UpdateDependentCommand>
{
    public UpdateDependentCommandValidator()
    {
        RuleFor(x => x.DependentId).NotEmpty();
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DateOfBirth).NotEqual(default(DateOnly));
        RuleFor(x => x.Gender).MaximumLength(20);
        RuleFor(x => x.Relationship).NotEmpty().MaximumLength(100);
    }
}

/// <summary>
/// Met à jour la personne et le lien de l'appelant ; publie <c>patient.dependent-updated</c> avec les noms des champs modifiés. Un représentant légal ne peut pas se rétrograder en aidant
/// si la personne est mineure et n'a pas d'autre représentant légal (<c>patient.last_legal_representative</c>).
/// </summary>
public sealed class UpdateDependentCommandHandler(
    IAccessGuard guard,
    DependentAccess access,
    IPatientAccountRepository accounts,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpdateDependentCommand, Result<PatientProfileResponse>>
{
    public async Task<Result<PatientProfileResponse>> HandleAsync(UpdateDependentCommand command, CancellationToken cancellationToken)
    {
        var allowed = await guard.IsSelfOrGuardianAsync(command.DependentId, cancellationToken);
        if (allowed.IsFailure)
            return Result.Failure<PatientProfileResponse>(allowed.Error);

        var resolved = await access.ResolveAsync(command.DependentId, requireLegalRepresentative: true, cancellationToken);
        if (resolved.IsFailure)
            return Result.Failure<PatientProfileResponse>(resolved.Error);

        var (caller, dependent, link) = resolved.Value;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);

        using (contextAccessor.Use(null, caller.Id))
        {
            if (!command.LegalRepresentative && dependent.IsMinor(today))
            {
                var guardians = await accounts.GetGuardiansOfAsync(dependent.Id, cancellationToken);
                if (!guardians.Any(g => g.LegalRepresentative && g.GuardianPatientId != caller.Id))
                    return Result.Failure<PatientProfileResponse>(PatientErrors.LastLegalRepresentative);
            }

            var updated = dependent.UpdateProfile(
                new PatientDetails(command.FirstName, command.LastName, command.DateOfBirth, command.Gender), requireAdult: false, today);
            if (updated.IsFailure)
                return Result.Failure<PatientProfileResponse>(updated.Error);

            var changed = updated.Value.ToList();
            if (!string.Equals(link.Relationship, command.Relationship.Trim(), StringComparison.Ordinal))
                changed.Add("relationship");
            if (link.LegalRepresentative != command.LegalRepresentative)
                changed.Add("legalRepresentative");

            link.Update(command.Relationship, command.LegalRepresentative);
            await outboxWriter.EnqueueAsync(
                "patient.dependent-updated",
                new DependentUpdatedIntegrationEvent
                {
                    DependentPatientId = dependent.Id,
                    GuardianPatientId = caller.Id,
                    Relationship = link.Relationship,
                    GuardianKind = link.GuardianKind,
                    ChangedFields = changed,
                    MissingFields = dependent.MissingFields(),
                    OccurredOn = now
                },
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(dependent.ToProfile([], link));
    }
}
