using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.CreateAvailabilityRule;

/// <summary>
/// Crée une plage (US-039, RG-033). Droits (D7) puis, sous le verrou consultatif du praticien (D5), contrôle des références et du chevauchement tous établissements confondus ;
/// le verrou est gardé jusqu'après l'enregistrement pour que deux créations concurrentes se sérialisent.
/// </summary>
public sealed class CreateAvailabilityRuleCommandHandler(
    IAgendaAccess access,
    IAgendaRepository repository,
    IProfessionalWindowsReader windows,
    IProfessionalLock professionalLock,
    IEstablishmentContext context,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    INextAvailabilityRecalculator recalculator) : ICommandHandler<CreateAvailabilityRuleCommand, Result<AvailabilityRuleResponse>>
{
    public async Task<Result<AvailabilityRuleResponse>> HandleAsync(CreateAvailabilityRuleCommand command, CancellationToken cancellationToken)
    {
        if (command.ProfessionalId == Guid.Empty || command.SiteId == Guid.Empty)
            return Result.Failure<AvailabilityRuleResponse>(AgendaErrors.InvalidAvailabilityRule("The practitioner and the site are required."));

        var times = AvailabilityRuleChecker.ParseTimes(command.StartTime, command.EndTime);
        if (times.IsFailure)
            return Result.Failure<AvailabilityRuleResponse>(times.Error);

        var allowed = await access.EnsureCanManageAsync(command.ProfessionalId, cancellationToken);
        if (allowed.IsFailure)
            return Result.Failure<AvailabilityRuleResponse>(allowed.Error);

        var created = AvailabilityRule.Create(
            context.EstablishmentId!.Value, command.ProfessionalId, command.SiteId, command.Weekday, times.Value.Start, times.Value.End,
            command.ActIds ?? [], command.OnlineBooking, command.ValidFrom, command.ValidTo);
        if (created.IsFailure)
            return Result.Failure<AvailabilityRuleResponse>(created.Error);

        var checker = new AvailabilityRuleChecker(repository, windows, context, clock);
        await using var _ = await professionalLock.AcquireAsync(command.ProfessionalId, cancellationToken);

        var references = await checker.CheckReferencesAsync(command.ProfessionalId, command.SiteId, created.Value.ActIds, cancellationToken);
        if (references.IsFailure)
            return Result.Failure<AvailabilityRuleResponse>(references.Error);

        var overlap = await checker.CheckOverlapAsync(
            command.ProfessionalId, null, command.Weekday, times.Value.Start, times.Value.End, command.ValidFrom, command.ValidTo, cancellationToken);
        if (overlap.IsFailure)
            return Result.Failure<AvailabilityRuleResponse>(overlap.Error);

        await repository.AddRuleAsync(created.Value, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await recalculator.TryRecomputeAsync(command.ProfessionalId, cancellationToken);
        return Result.Success(created.Value.ToResponse());
    }
}
