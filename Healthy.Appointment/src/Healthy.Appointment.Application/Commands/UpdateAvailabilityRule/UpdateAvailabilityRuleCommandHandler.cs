using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.UpdateAvailabilityRule;

/// <summary>Modifie une plage : mêmes contrôles que la création ; la plage modifiée ne se compare pas à elle-même ; <c>404</c> si elle est inconnue ou d'un autre établissement.</summary>
public sealed class UpdateAvailabilityRuleCommandHandler(
    IAgendaAccess access,
    IAgendaRepository repository,
    IProfessionalWindowsReader windows,
    IProfessionalLock professionalLock,
    IEstablishmentContext context,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    INextAvailabilityRecalculator recalculator) : ICommandHandler<UpdateAvailabilityRuleCommand, Result<AvailabilityRuleResponse>>
{
    public async Task<Result<AvailabilityRuleResponse>> HandleAsync(UpdateAvailabilityRuleCommand command, CancellationToken cancellationToken)
    {
        var rule = await repository.GetRuleAsync(command.RuleId, cancellationToken);
        if (rule is null)
            return Result.Failure<AvailabilityRuleResponse>(AgendaErrors.AvailabilityRuleNotFound(command.RuleId));

        var allowed = await access.EnsureCanManageAsync(rule.ProfessionalId, cancellationToken);
        if (allowed.IsFailure)
            return Result.Failure<AvailabilityRuleResponse>(allowed.Error);

        if (command.ProfessionalId != rule.ProfessionalId)
            return Result.Failure<AvailabilityRuleResponse>(AgendaErrors.InvalidAvailabilityRule("The practitioner of a rule cannot change."));

        var times = AvailabilityRuleChecker.ParseTimes(command.StartTime, command.EndTime);
        if (times.IsFailure)
            return Result.Failure<AvailabilityRuleResponse>(times.Error);

        // Contrôle de forme sur une copie jetable : la plage suivie n'est modifiée qu'une fois tous les contrôles passés.
        var shape = AvailabilityRule.Create(
            rule.EstablishmentId, rule.ProfessionalId, command.SiteId, command.Weekday, times.Value.Start, times.Value.End,
            command.ActIds ?? [], command.OnlineBooking, command.ValidFrom, command.ValidTo);
        if (shape.IsFailure)
            return Result.Failure<AvailabilityRuleResponse>(shape.Error);

        var checker = new AvailabilityRuleChecker(repository, windows, context, clock);
        await using var _ = await professionalLock.AcquireAsync(rule.ProfessionalId, cancellationToken);

        var references = await checker.CheckReferencesAsync(rule.ProfessionalId, command.SiteId, shape.Value.ActIds, cancellationToken);
        if (references.IsFailure)
            return Result.Failure<AvailabilityRuleResponse>(references.Error);

        var overlap = await checker.CheckOverlapAsync(
            rule.ProfessionalId, rule.Id, command.Weekday, times.Value.Start, times.Value.End, command.ValidFrom, command.ValidTo, cancellationToken);
        if (overlap.IsFailure)
            return Result.Failure<AvailabilityRuleResponse>(overlap.Error);

        var updated = rule.Update(command.SiteId, command.Weekday, times.Value.Start, times.Value.End, shape.Value.ActIds, command.OnlineBooking, command.ValidFrom, command.ValidTo);
        if (updated.IsFailure)
            return Result.Failure<AvailabilityRuleResponse>(updated.Error);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await recalculator.TryRecomputeAsync(rule.ProfessionalId, cancellationToken);
        return Result.Success(rule.ToResponse());
    }
}
