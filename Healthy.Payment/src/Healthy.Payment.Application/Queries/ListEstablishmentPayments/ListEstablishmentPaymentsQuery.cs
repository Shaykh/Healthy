using Healthy.Payment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Queries.ListEstablishmentPayments;

public sealed record ListEstablishmentPaymentsQuery(string? Status, string? AppointmentCode, string? From, string? To, int Page, int PageSize)
    : IQuery<Result<PagedPaymentsResponse>>;
