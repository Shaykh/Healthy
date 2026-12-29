using Healthy.Payment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Queries.ListMyPayments;

public sealed record ListMyPaymentsQuery(string? AppointmentId, string? PatientId, int Page, int PageSize) : IQuery<Result<PagedPaymentsResponse>>;
