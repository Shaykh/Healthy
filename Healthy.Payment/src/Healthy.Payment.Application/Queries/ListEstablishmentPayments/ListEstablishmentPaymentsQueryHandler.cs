using Healthy.Payment.Application.DTOs;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Queries.ListEstablishmentPayments;

/// <summary>Paiements de l'établissement actif seulement, avec les motifs des remboursements manuels et sans <c>redirectUrl</c>.</summary>
public sealed class ListEstablishmentPaymentsQueryHandler(
    IEstablishmentContext context,
    IAccessGuard guard,
    IPaymentRepository payments,
    IRefundRepository refunds) : IQueryHandler<ListEstablishmentPaymentsQuery, Result<PagedPaymentsResponse>>
{
    public async Task<Result<PagedPaymentsResponse>> HandleAsync(ListEstablishmentPaymentsQuery query, CancellationToken cancellationToken)
    {
        if (context.EstablishmentId is not { } establishment || guard.IsActiveEstablishment(establishment).IsFailure)
            return Fail(PaymentErrors.NotFound());
        if (!ListFilters.TryStatus(query.Status, out var status) || !ListFilters.TryPeriod(query.From, query.To, out var from, out var to))
            return Fail(PaymentErrors.InvalidQuery("A filter is invalid."));

        var (page, pageSize) = ListFilters.Paging(query.Page, query.PageSize);
        var code = string.IsNullOrWhiteSpace(query.AppointmentCode) ? null : query.AppointmentCode.Trim();
        var (items, total) = await payments.ListAsync(
            new PaymentFilter(EstablishmentId: establishment, AppointmentCode: code, Status: status, From: from, To: to), page, pageSize, cancellationToken);
        var related = await refunds.ListByPaymentsAsync(items.Select(p => p.Id).ToList(), cancellationToken);
        return Result.Success(new PagedPaymentsResponse(items.Select(p => p.ToResponse(related, PaymentAudience.Establishment)).ToList(), page, pageSize, total));
    }

    private static Result<PagedPaymentsResponse> Fail(Error error) => Result.Failure<PagedPaymentsResponse>(error);
}
