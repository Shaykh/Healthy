using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.UnblockSlots;

/// <summary>Lève un blocage : <c>404</c> si l'identifiant n'est pas un blocage de l'établissement actif ; <c>403</c> pour un praticien qui agit sur le blocage d'un confrère.</summary>
public sealed class UnblockSlotsCommandHandler(IAgendaAccess access, IAgendaRepository repository, IUnitOfWork unitOfWork, INextAvailabilityRecalculator recalculator)
    : ICommandHandler<UnblockSlotsCommand, Result>
{
    public async Task<Result> HandleAsync(UnblockSlotsCommand command, CancellationToken cancellationToken)
    {
        var block = await repository.GetOccupiedAsync(command.BlockId, cancellationToken);
        if (block is not { State: OccupiedSlot.BlockedState })
            return Result.Failure(AgendaErrors.BlockNotFound(command.BlockId));

        var allowed = await access.EnsureCanManageAsync(block.ProfessionalId, cancellationToken);
        if (allowed.IsFailure)
            return allowed;

        repository.RemoveOccupied(block);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await recalculator.TryRecomputeAsync(block.ProfessionalId, cancellationToken);
        return Result.Success();
    }
}
