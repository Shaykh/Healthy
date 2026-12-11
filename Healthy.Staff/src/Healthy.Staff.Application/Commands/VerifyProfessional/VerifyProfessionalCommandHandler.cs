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

namespace Healthy.Staff.Application.Commands.VerifyProfessional;

/// <summary>
/// Valide le professionnel (<c>pending</c> vers <c>verified</c>) ou lève sa suspension (<c>suspended</c> vers <c>verified</c>, D10). Publie
/// <c>staff.professional-verified</c> (republié à la levée) et l'action du journal d'audit (D14, <c>verify</c> ou <c>lift-suspension</c>) dans la même transaction.
/// </summary>
public sealed class VerifyProfessionalCommandHandler(
    IProfessionalRepository professionals,
    ICurrentUser user,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<VerifyProfessionalCommand, Result<ProfessionalResponse>>
{
    public async Task<Result<ProfessionalResponse>> HandleAsync(VerifyProfessionalCommand command, CancellationToken cancellationToken)
    {
        var professional = await professionals.GetAsync(command.ProfessionalId, cancellationToken);
        if (professional is null)
            return Result.Failure<ProfessionalResponse>(StaffErrors.ProfessionalNotFound(command.ProfessionalId));

        var liftingSuspension = professional.Status == VerificationStatus.Suspended;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var verified = professional.Verify(user.Subject ?? string.Empty, now);
        if (verified.IsFailure)
            return Result.Failure<ProfessionalResponse>(verified.Error);

        await outboxWriter.EnqueueAsync(
            "staff.professional-verified",
            new ProfessionalVerifiedIntegrationEvent
            {
                ProfessionalId = professional.Id,
                Profession = professional.Profession,
                SpecialtyCodes = professional.SpecialtyCodes.ToList(),
                VerifiedAt = now,
                VerifiedBy = user.Subject ?? string.Empty,
                OccurredOn = now
            },
            cancellationToken);
        await outboxWriter.EnqueueAsync(
            AdminAuditEvents.RoutingKey,
            AdminAuditEvents.Create(user, liftingSuspension ? "lift-suspension" : "verify", "professional", professional.Id.ToString(), null, now),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(professional.ToResponse(await professionals.GetDocumentsAsync(professional.Id, cancellationToken)));
    }
}
