using FluentValidation;
using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Application.Queries.SupportGetAccount;
using Healthy.Patient.Domain.Accounts;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Queries.SupportSearchAccounts;

/// <summary>Recherche d'un compte patient par téléphone E.164 exact (<c>supportSearchAccounts</c>, POL-193, RG-019).</summary>
public sealed record SupportSearchAccountsQuery(string Phone, int Page, int PageSize) : IQuery<Result<PagedResult<PatientSummaryResponse>>>;

/// <summary>Validateur de <see cref="SupportSearchAccountsQuery"/> : numéro E.164 obligatoire (aucune recherche partielle).</summary>
public sealed class SupportSearchAccountsQueryValidator : AbstractValidator<SupportSearchAccountsQuery>
{
    public SupportSearchAccountsQueryValidator()
    {
        RuleFor(x => x.Phone).NotEmpty().Must(PhoneNumbers.IsValid).WithErrorCode("patient.invalid_phone").WithMessage("The phone number must be a Côte d'Ivoire number in E.164 format.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

/// <summary>
/// Aucun résultat : liste vide. Chaque consultation est journalisée (<c>support-view</c>) : une entrée par compte trouvé ; sans résultat, une entrée de sujet <c>none</c> (le numéro saisi
/// n'est jamais écrit dans le journal).
/// </summary>
public sealed class SupportSearchAccountsQueryHandler(
    ISupportPatientAccountReader reader,
    ICurrentUser user,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IQueryHandler<SupportSearchAccountsQuery, Result<PagedResult<PatientSummaryResponse>>>
{
    public async Task<Result<PagedResult<PatientSummaryResponse>>> HandleAsync(SupportSearchAccountsQuery query, CancellationToken cancellationToken)
    {
        var (rows, total) = await reader.SearchByPhoneAsync(query.Phone, query.Page, query.PageSize, cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var row in rows)
        {
            await outboxWriter.EnqueueAsync(
                PatientAdminAuditEvents.RoutingKey, PatientAdminAuditEvents.Create(user, "support-view", row.PatientId.ToString(), null, now), cancellationToken);
        }

        if (rows.Count == 0)
        {
            await outboxWriter.EnqueueAsync(
                PatientAdminAuditEvents.RoutingKey, PatientAdminAuditEvents.Create(user, "support-view", "none", null, now), cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var items = rows
            .Select(r => new PatientSummaryResponse(r.PatientId, $"{r.FirstName} {r.LastName}".Trim(), r.DateOfBirth, PhoneNumbers.Mask(r.PhoneNumber), SupportStatus.ToContract(r.Status)))
            .ToList();
        return Result.Success(new PagedResult<PatientSummaryResponse> { Items = items, Page = query.Page, PageSize = query.PageSize, TotalCount = total });
    }
}
