using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.BlockSlots;

/// <summary>
/// Bloque une période (US-040, RG-045). Refus <c>409</c> avec la liste des rendez-vous (périodes <c>booked</c> ou <c>held</c> de l'établissement actif) ou si un blocage
/// se recoupe ; un recoupement avec un blocage d'un autre établissement est levé par la contrainte d'exclusion à l'enregistrement.
/// </summary>
public sealed class BlockSlotsCommandHandler(IAgendaAccess access, IAgendaRepository repository, IEstablishmentContext context, IUnitOfWork unitOfWork, INextAvailabilityRecalculator recalculator)
    : ICommandHandler<BlockSlotsCommand, Result<BlockResponse>>
{
    public async Task<Result<BlockResponse>> HandleAsync(BlockSlotsCommand command, CancellationToken cancellationToken)
    {
        var from = AgendaFormats.ToUtc(command.From);
        var to = AgendaFormats.ToUtc(command.To);
        if (to <= from)
            return Result.Failure<BlockResponse>(AgendaErrors.InvalidBlock("The end of the block must be after its start."));

        var allowed = await access.EnsureCanManageAsync(command.ProfessionalId, cancellationToken);
        if (allowed.IsFailure)
            return Result.Failure<BlockResponse>(allowed.Error);

        var existing = await repository.ListOccupiedAsync(command.ProfessionalId, from, to, cancellationToken);
        var appointments = existing.Where(s => s.State != OccupiedSlot.BlockedState).OrderBy(s => s.Start).Select(s => (s.Id, s.Start)).ToList();
        if (appointments.Count > 0)
            return Result.Failure<BlockResponse>(AgendaErrors.BlockHasAppointments(appointments));
        if (existing.Count > 0)
            return Result.Failure<BlockResponse>(AgendaErrors.BlockOverlap());

        var block = OccupiedSlot.CreateBlock(context.EstablishmentId!.Value, command.ProfessionalId, from, to, command.Reason);
        if (block.IsFailure)
            return Result.Failure<BlockResponse>(block.Error);

        await repository.AddOccupiedAsync(block.Value, cancellationToken);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (OccupiedPeriodConflictException)
        {
            return Result.Failure<BlockResponse>(AgendaErrors.BlockOverlap());
        }

        await recalculator.TryRecomputeAsync(command.ProfessionalId, cancellationToken);
        return Result.Success(block.Value.ToBlockResponse());
    }
}
