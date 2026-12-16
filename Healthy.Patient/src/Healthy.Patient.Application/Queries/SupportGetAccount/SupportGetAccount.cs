using FluentValidation;
using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Domain.Accounts;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Queries.SupportGetAccount;

/// <summary>Fiche administrative d'un compte patient pour le support (<c>supportGetAccount</c>, POL-193, RG-019).</summary>
public sealed record SupportGetAccountQuery(Guid PatientId) : IQuery<Result<SupportPatientAccountResponse>>;

/// <summary>Validateur de <see cref="SupportGetAccountQuery"/>.</summary>
public sealed class SupportGetAccountQueryValidator : AbstractValidator<SupportGetAccountQuery>
{
    public SupportGetAccountQueryValidator() => RuleFor(x => x.PatientId).NotEmpty();
}

/// <summary>
/// Lit la vue de support (téléphone masqué sauf les 2 derniers chiffres) ; <c>404</c> si le compte n'existe pas. Chaque consultation réussie est journalisée dans la même transaction
/// (<c>patient.admin-action-recorded</c>, <c>support-view</c>).
/// </summary>
public sealed class SupportGetAccountQueryHandler(
    ISupportPatientAccountReader reader,
    ICurrentUser user,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IQueryHandler<SupportGetAccountQuery, Result<SupportPatientAccountResponse>>
{
    public async Task<Result<SupportPatientAccountResponse>> HandleAsync(SupportGetAccountQuery query, CancellationToken cancellationToken)
    {
        var row = await reader.FindAsync(query.PatientId, cancellationToken);
        if (row is null)
            return Result.Failure<SupportPatientAccountResponse>(Error.NotFound("patient.not_found", "Patient", query.PatientId));

        var now = timeProvider.GetUtcNow().UtcDateTime;
        await outboxWriter.EnqueueAsync(
            PatientAdminAuditEvents.RoutingKey, PatientAdminAuditEvents.Create(user, "support-view", row.PatientId.ToString(), null, now), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new SupportPatientAccountResponse(
            row.PatientId, row.FirstName, row.LastName, row.DateOfBirth, PhoneNumbers.Mask(row.PhoneNumber), SupportStatus.ToContract(row.Status), row.DependentsCount, row.RegisteredAt));
    }
}

/// <summary>Conversion du statut stocké vers la valeur de contrat.</summary>
internal static class SupportStatus
{
    public static string ToContract(string stored) =>
        Enum.TryParse<PatientStatus>(stored, out var status) ? status.ToContract() : "active";
}
