using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Commands.RejectProfessional;

/// <summary>Refuse le professionnel en examen (RG-014) : publie <c>staff.professional-rejected</c> (e-mail avec le motif) et l'audit <c>reject</c> dans la même transaction.</summary>
public sealed class RejectProfessionalCommandHandler(
    IProfessionalRepository professionals,
    ICurrentUser user,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RejectProfessionalCommand, Result<ProfessionalResponse>>
{
    public async Task<Result<ProfessionalResponse>> HandleAsync(RejectProfessionalCommand command, CancellationToken cancellationToken)
    {
        var professional = await professionals.GetAsync(command.ProfessionalId, cancellationToken);
        if (professional is null)
            return Result.Failure<ProfessionalResponse>(StaffErrors.ProfessionalNotFound(command.ProfessionalId));

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var rejected = professional.Reject(command.Reason, now);
        if (rejected.IsFailure)
            return Result.Failure<ProfessionalResponse>(rejected.Error);

        await outboxWriter.EnqueueAsync(
            "staff.professional-rejected",
            new ProfessionalRejectedIntegrationEvent { ProfessionalId = professional.Id, Reason = professional.RejectionReason ?? string.Empty, RejectedAt = now, OccurredOn = now },
            cancellationToken);
        await outboxWriter.EnqueueAsync(
            AdminAuditEvents.RoutingKey,
            AdminAuditEvents.Create(user, "reject", "professional", professional.Id.ToString(), professional.RejectionReason, now),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(professional.ToResponse(await professionals.GetDocumentsAsync(professional.Id, cancellationToken)));
    }
}
