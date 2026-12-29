using Healthy.Payment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Queries.ListPlatformPayments;

public sealed record ListPlatformPaymentsQuery(
    string? Status, string? OlderThanMinutes, string? Alert, string? EstablishmentId, string? From, string? To, int Page, int PageSize)
    : IQuery<Result<PagedPlatformPaymentsResponse>>;
