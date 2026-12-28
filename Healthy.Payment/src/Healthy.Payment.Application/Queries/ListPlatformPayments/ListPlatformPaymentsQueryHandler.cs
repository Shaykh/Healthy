using System.Globalization;
using Healthy.Payment.Application.DTOs;
using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Queries.ListPlatformPayments;

/// <summary>Liste de la supervision, lue par les vues en lecture seule (D15).</summary>
public sealed class ListPlatformPaymentsQueryHandler(ISupervisionReader reader, TimeProvider clock)
    : IQueryHandler<ListPlatformPaymentsQuery, Result<PagedPlatformPaymentsResponse>>
{
    private const int MaxAgeMinutes = 5_256_000;

    public async Task<Result<PagedPlatformPaymentsResponse>> HandleAsync(ListPlatformPaymentsQuery query, CancellationToken cancellationToken)
    {
        if (!ListFilters.TryStatus(query.Status, out var status)
            || !ListFilters.TryPeriod(query.From, query.To, out var from, out var to)
            || !ListFilters.TryGuid(query.EstablishmentId, out var establishment))
            return Fail("A filter is invalid.");

        int? olderThan = null;
        if (!string.IsNullOrEmpty(query.OlderThanMinutes))
        {
            if (!int.TryParse(query.OlderThanMinutes, CultureInfo.InvariantCulture, out var minutes) || minutes is < 0 or > MaxAgeMinutes)
                return Fail("The olderThanMinutes filter is invalid.");
            olderThan = minutes;
        }

        PaymentAlert? alert = null;
        if (!string.IsNullOrEmpty(query.Alert))
        {
            var matches = Enum.GetValues<PaymentAlert>().Where(a => a.ToWire() == query.Alert).ToList();
            if (matches.Count == 0)
                return Fail("The alert filter is unknown.");
            alert = matches[0];
        }

        var (page, pageSize) = ListFilters.Paging(query.Page, query.PageSize);
        var (items, total) = await reader.ListAsync(
            new SupervisionFilter(status, olderThan, alert, establishment, from, to), clock.GetUtcNow().UtcDateTime, page, pageSize, cancellationToken);
        return Result.Success(new PagedPlatformPaymentsResponse(items.Select(p => p.ToResponse()).ToList(), page, pageSize, total));
    }

    private static Result<PagedPlatformPaymentsResponse> Fail(string message) =>
        Result.Failure<PagedPlatformPaymentsResponse>(PaymentErrors.InvalidQuery(message));
}
