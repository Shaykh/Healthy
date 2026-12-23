using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.DeleteAvailabilityRule;

/// <summary>Supprime une plage : <c>404</c> si elle est inconnue ou d'un autre établissement ; <c>403</c> pour un praticien qui agit sur la plage d'un confrère.</summary>
public sealed class DeleteAvailabilityRuleCommandHandler(IAgendaAccess access, IAgendaRepository repository, IUnitOfWork unitOfWork, INextAvailabilityRecalculator recalculator)
    : ICommandHandler<DeleteAvailabilityRuleCommand, Result>
{
    public async Task<Result> HandleAsync(DeleteAvailabilityRuleCommand command, CancellationToken cancellationToken)
    {
        var rule = await repository.GetRuleAsync(command.RuleId, cancellationToken);
        if (rule is null)
            return Result.Failure(AgendaErrors.AvailabilityRuleNotFound(command.RuleId));

        var allowed = await access.EnsureCanManageAsync(rule.ProfessionalId, cancellationToken);
        if (allowed.IsFailure)
            return allowed;

        repository.RemoveRule(rule);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await recalculator.TryRecomputeAsync(rule.ProfessionalId, cancellationToken);
        return Result.Success();
    }
}
