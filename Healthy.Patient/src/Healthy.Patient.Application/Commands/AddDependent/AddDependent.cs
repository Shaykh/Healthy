using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Aggregates;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Commands.AddDependent;

/// <summary>Ajoute une personne à charge (<c>addDependent</c>, POL-120, <c>[Idempotent]</c> à l'API) : toujours une nouvelle personne, sans rapprochement par identité (D3).</summary>
public sealed record AddDependentCommand(
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? Gender,
    string Relationship,
    bool LegalRepresentative) : ICommand<Result<PatientProfileResponse>>;

/// <summary>Validateur de <see cref="AddDependentCommand"/>.</summary>
public sealed class AddDependentCommandValidator : AbstractValidator<AddDependentCommand>
{
    public AddDependentCommandValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DateOfBirth).NotEqual(default(DateOnly));
        RuleFor(x => x.Gender).MaximumLength(20);
        RuleFor(x => x.Relationship).NotEmpty().MaximumLength(100);
    }
}

/// <summary>
/// Crée la personne (sans compte ni téléphone, un mineur est accepté) et le lien de l'appelant, qui en est le premier responsable ; publie <c>patient.dependent-added</c> (RG-004).
/// L'appelant doit avoir un profil.
/// </summary>
public sealed class AddDependentCommandHandler(
    CurrentPatientResolver resolver,
    IPatientAccountRepository accounts,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<AddDependentCommand, Result<PatientProfileResponse>>
{
    public async Task<Result<PatientProfileResponse>> HandleAsync(AddDependentCommand command, CancellationToken cancellationToken)
    {
        var caller = await resolver.ResolveAsync(cancellationToken);
        if (caller is null)
            return Result.Failure<PatientProfileResponse>(PatientErrors.ProfileNotFound);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var number = await accounts.NextPatientNumberAsync(now.Year, cancellationToken);
        var created = PatientAggregate.CreateDependent(
            new PatientDetails(command.FirstName, command.LastName, command.DateOfBirth, command.Gender), number, now);
        if (created.IsFailure)
            return Result.Failure<PatientProfileResponse>(created.Error);

        var dependent = created.Value;
        var link = Dependency.Create(caller.Id, dependent.Id, command.Relationship, command.LegalRepresentative, now);
        if (link.IsFailure)
            return Result.Failure<PatientProfileResponse>(link.Error);

        using (contextAccessor.Use(null, caller.Id))
        {
            await accounts.AddAsync(dependent, cancellationToken);
            await accounts.AddDependencyAsync(link.Value, cancellationToken);
            await outboxWriter.EnqueueAsync(
                "patient.dependent-added",
                new DependentAddedIntegrationEvent
                {
                    GuardianPatientId = caller.Id,
                    DependentPatientId = dependent.Id,
                    Relationship = link.Value.Relationship,
                    LegalRepresentative = link.Value.LegalRepresentative,
                    GuardianKind = link.Value.GuardianKind,
                    MissingFields = dependent.MissingFields(),
                    OccurredOn = now
                },
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(dependent.ToProfile([], link.Value));
    }
}
