using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;

namespace Healthy.Patient.Application.Commands.AddDependentGuardian;

/// <summary>
/// Ajoute un second responsable à une personne à charge (<c>addDependentGuardian</c>, POL-120, <c>self-or-guardian</c>, <c>[Idempotent]</c> à l'API) ; réservé à un représentant légal.
/// Le second responsable est désigné par le téléphone E.164 de son compte patient (D3).
/// </summary>
public sealed record AddDependentGuardianCommand(Guid DependentId, string Phone, bool LegalRepresentative) : ICommand<Result<PatientProfileResponse>>;

/// <summary>Validateur de <see cref="AddDependentGuardianCommand"/>.</summary>
public sealed class AddDependentGuardianCommandValidator : AbstractValidator<AddDependentGuardianCommand>
{
    public AddDependentGuardianCommandValidator()
    {
        RuleFor(x => x.DependentId).NotEmpty();
        RuleFor(x => x.Phone).NotEmpty().Must(PhoneNumbers.IsValid).WithErrorCode("patient.invalid_phone").WithMessage("The phone number must be a Côte d'Ivoire number in E.164 format.");
    }
}

/// <summary>
/// Ordre des contrôles : portée (<c>404</c>), représentant légal (<c>403</c>), au plus 2 responsables (<c>409</c> <c>patient.guardian_limit_reached</c>), compte du numéro (<c>404</c> sans distinguer
/// un numéro inconnu d'une personne hors portée : réponse identique, D3). Un responsable déjà lié est renvoyé sans second lien ni second événement (rejeu). Publie
/// <c>patient.dependent-guardian-added</c>.
/// </summary>
public sealed class AddDependentGuardianCommandHandler(
    IAccessGuard guard,
    DependentAccess access,
    IPatientAccountRepository accounts,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<AddDependentGuardianCommand, Result<PatientProfileResponse>>
{
    /// <summary>Nature du lien du second responsable, que le contrat ne demande pas.</summary>
    internal const string DefaultRelationship = "other";

    public async Task<Result<PatientProfileResponse>> HandleAsync(AddDependentGuardianCommand command, CancellationToken cancellationToken)
    {
        var allowed = await guard.IsSelfOrGuardianAsync(command.DependentId, cancellationToken);
        if (allowed.IsFailure)
            return Result.Failure<PatientProfileResponse>(allowed.Error);

        var resolved = await access.ResolveAsync(command.DependentId, requireLegalRepresentative: true, cancellationToken);
        if (resolved.IsFailure)
            return Result.Failure<PatientProfileResponse>(resolved.Error);

        var (caller, dependent, link) = resolved.Value;
        var now = timeProvider.GetUtcNow().UtcDateTime;

        using (contextAccessor.Use(null, caller.Id))
        {
            var guardians = await accounts.GetGuardiansOfAsync(dependent.Id, cancellationToken);
            if (guardians.Count >= Dependency.MaxGuardians)
                return Result.Failure<PatientProfileResponse>(PatientErrors.GuardianLimitReached);

            // Autre compte : la fiche n'est pas lisible (RLS de Patients) ; seul l'identifiant d'un compte de statut « actif » est connu (fonction SECURITY DEFINER) : un compte en attente de suppression
            // n'est pas désignable (REV-13-007). Réponse 404 indistinguable d'un numéro inconnu (D3).
            if (await accounts.FindGuardianCandidateIdByPhoneAsync(command.Phone, cancellationToken) is not { } accountId || accountId == caller.Id || accountId == dependent.Id)
                return Result.Failure<PatientProfileResponse>(AccessGuardErrors.OutOfScope);

            if (guardians.Any(g => g.GuardianPatientId == accountId))
                return Result.Success(dependent.ToProfile([], link));

            var created = Dependency.Create(accountId, dependent.Id, DefaultRelationship, command.LegalRepresentative, now);
            if (created.IsFailure)
                return Result.Failure<PatientProfileResponse>(created.Error);

            await accounts.AddDependencyAsync(created.Value, cancellationToken);
            await outboxWriter.EnqueueAsync(
                "patient.dependent-guardian-added",
                new DependentGuardianAddedIntegrationEvent
                {
                    DependentPatientId = dependent.Id,
                    GuardianPatientId = accountId,
                    AddedByPatientId = caller.Id,
                    GuardianKind = created.Value.GuardianKind,
                    OccurredOn = now
                },
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(dependent.ToProfile([], link));
    }
}
