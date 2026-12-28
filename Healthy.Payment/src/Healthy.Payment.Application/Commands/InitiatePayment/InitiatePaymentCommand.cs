using Healthy.Payment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Commands.InitiatePayment;

/// <summary>Initie le paiement d'un rendez-vous (<c>initiatePayment</c>) : le montant vient toujours du serveur.</summary>
public sealed record InitiatePaymentCommand(Guid AppointmentId, string? Channel, string? PayerPhone) : ICommand<Result<PaymentResponse>>
{
    /// <summary>Le numéro payeur ne figure jamais dans un texte de diagnostic (D13).</summary>
    public override string ToString() => $"InitiatePaymentCommand {{ AppointmentId = {AppointmentId} }}";
}
