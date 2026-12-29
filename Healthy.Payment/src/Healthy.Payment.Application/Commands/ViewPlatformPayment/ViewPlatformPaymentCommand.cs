using Healthy.Payment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Commands.ViewPlatformPayment;

/// <summary>Consultation d'un paiement en supervision (<c>getPlatformPayment</c>) : une commande, car elle est journalisée.</summary>
public sealed record ViewPlatformPaymentCommand(Guid PaymentId) : ICommand<Result<PlatformPaymentDetailResponse>>;
