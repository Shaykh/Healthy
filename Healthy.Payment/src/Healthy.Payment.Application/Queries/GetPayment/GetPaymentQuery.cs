using Healthy.Payment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Queries.GetPayment;

public sealed record GetPaymentQuery(Guid PaymentId) : IQuery<Result<PaymentResponse>>;
