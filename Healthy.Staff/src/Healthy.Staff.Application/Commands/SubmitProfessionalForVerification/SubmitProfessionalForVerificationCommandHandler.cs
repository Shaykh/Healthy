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

namespace Healthy.Staff.Application.Commands.SubmitProfessionalForVerification;

/// <summary>
/// Soumet le profil (RG-010) : les pièces connues par la projection de <c>compliance.verification-document-added</c> sont comparées à celles que la profession exige ;
/// la pièce manquante est nommée (<c>staff.missing_document</c>). Publie <c>staff.professional-submitted</c>.
/// </summary>
public sealed class SubmitProfessionalForVerificationCommandHandler(
    IProfessionalRepository professionals,
    ICurrentUser user,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SubmitProfessionalForVerificationCommand, Result<ProfessionalResponse>>
{
    public async Task<Result<ProfessionalResponse>> HandleAsync(SubmitProfessionalForVerificationCommand command, CancellationToken cancellationToken)
    {
        if (!user.IsAuthenticated || user.Subject is null)
            return Result.Failure<ProfessionalResponse>(Error.Unauthenticated("An authenticated professional is required."));

        var professional = await professionals.GetByKeycloakUserIdAsync(user.Subject, cancellationToken);
        if (professional is null)
            return Result.Failure<ProfessionalResponse>(StaffErrors.ProfessionalNotFound(user.Subject));

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var documents = await professionals.GetDocumentsAsync(professional.Id, cancellationToken);
        var requiresOrder = await ProfessionalDocuments.RequiresOrderRegistrationAsync(professionals, professional.Profession, cancellationToken);

        var submitted = professional.Submit(documents.Select(d => d.Kind), requiresOrder, now);
        if (submitted.IsFailure)
            return Result.Failure<ProfessionalResponse>(submitted.Error);

        await outboxWriter.EnqueueAsync(
            "staff.professional-submitted",
            new ProfessionalSubmittedIntegrationEvent { ProfessionalId = professional.Id, SubmittedAt = now, OccurredOn = now },
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(professional.ToResponse(documents));
    }
}
