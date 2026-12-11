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

namespace Healthy.Staff.Application.Commands.CreateAct;

/// <summary>
/// Crée un acte (RG-018). ABAC : établissement actif puis <c>own-agenda</c> (<c>IAccessGuard.IsOwnAgenda</c> : administrateur de l'établissement, ou praticien
/// pour son propre agenda), sinon <c>404</c> ; le professionnel doit être membre actif avec le rôle <c>practitioner</c> de l'établissement actif (<c>404</c> sinon). Publie <c>staff.act-changed</c>.
/// </summary>
public sealed class CreateActCommandHandler(
    IActRepository acts,
    IMembershipRepository memberships,
    IAccessGuard guard,
    IEstablishmentContext context,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateActCommand, Result<ActResponse>>
{
    public async Task<Result<ActResponse>> HandleAsync(CreateActCommand command, CancellationToken cancellationToken)
    {
        var scope = ActiveEstablishment.Resolve(context, guard.IsActiveEstablishment);
        if (scope.IsFailure)
            return Result.Failure<ActResponse>(scope.Error);

        var ownAgenda = guard.IsOwnAgenda(command.ProfessionalId);
        if (ownAgenda.IsFailure)
            return Result.Failure<ActResponse>(ownAgenda.Error);

        var practitioner = await memberships.FindOpenByProfessionalAsync(command.ProfessionalId, cancellationToken);
        if (practitioner is not { IsActivePractitioner: true })
            return Result.Failure<ActResponse>(StaffErrors.ActProfessionalNotPractitioner(command.ProfessionalId));

        var created = Act.Create(scope.Value, command.ProfessionalId, command.Label, command.DurationMinutes, command.FeeXof, command.DepositXof, command.CmuCovered, command.OnlineBooking);
        if (created.IsFailure)
            return Result.Failure<ActResponse>(created.Error);

        await acts.AddAsync(created.Value, cancellationToken);
        await outboxWriter.EnqueueAsync("staff.act-changed", ActEvents.Changed(created.Value, deleted: false), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(created.Value.ToResponse());
    }
}
