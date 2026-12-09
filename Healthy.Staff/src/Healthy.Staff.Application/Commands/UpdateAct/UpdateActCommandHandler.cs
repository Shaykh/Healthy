using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Commands.UpdateAct;

/// <summary>
/// Modifie un acte. L'acte est lu sous la RLS (<c>404</c> hors de l'établissement actif) puis <c>own-agenda</c> est contrôlé pour le professionnel actuel de l'acte et,
/// s'il change, pour le nouveau ; le professionnel retenu doit être praticien actif de l'établissement (<c>404</c> sinon). Publie <c>staff.act-changed</c>.
/// </summary>
public sealed class UpdateActCommandHandler(
    IActRepository acts,
    IMembershipRepository memberships,
    IAccessGuard guard,
    IEstablishmentContext context,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateActCommand, Result<ActResponse>>
{
    public async Task<Result<ActResponse>> HandleAsync(UpdateActCommand command, CancellationToken cancellationToken)
    {
        var scope = ActiveEstablishment.Resolve(context, guard.IsActiveEstablishment);
        if (scope.IsFailure)
            return Result.Failure<ActResponse>(scope.Error);

        var act = await acts.GetAsync(command.ActId, cancellationToken);
        if (act is null)
            return Result.Failure<ActResponse>(StaffErrors.ActNotFound(command.ActId));

        var current = guard.IsOwnAgenda(act.ProfessionalId);
        if (current.IsFailure)
            return Result.Failure<ActResponse>(current.Error);
        if (command.ProfessionalId != act.ProfessionalId)
        {
            var target = guard.IsOwnAgenda(command.ProfessionalId);
            if (target.IsFailure)
                return Result.Failure<ActResponse>(target.Error);
        }

        var practitioner = await memberships.FindOpenByProfessionalAsync(command.ProfessionalId, cancellationToken);
        if (practitioner is not { IsActivePractitioner: true })
            return Result.Failure<ActResponse>(StaffErrors.ActProfessionalNotPractitioner(command.ProfessionalId));

        var updated = act.Update(command.ProfessionalId, command.Label, command.DurationMinutes, command.FeeXof, command.DepositXof, command.CmuCovered, command.OnlineBooking);
        if (updated.IsFailure)
            return Result.Failure<ActResponse>(updated.Error);

        await outboxWriter.EnqueueAsync("staff.act-changed", ActEvents.Changed(act, deleted: false), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(act.ToResponse());
    }
}
