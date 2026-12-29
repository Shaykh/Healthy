using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Api.Generated;
using Healthy.Mobile.Core.Api.Generated.Models;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.Payments;

/// <summary>Appels du paiement en ligne (itération 17) ; les erreurs sont rendues en <see cref="ApiResult"/>.</summary>
public interface IPaymentApi
{
    /// <summary><c>initiatePayment</c>. Le numéro payeur (absent pour la carte) est transmis et jamais conservé.</summary>
    Task<ApiResult<PaymentModel>> InitiateAsync(Guid appointmentId, string channel, string? payerPhone, Guid idempotencyKey, CancellationToken cancellationToken = default);

    /// <summary><c>listMyPayments</c>, du plus récent au plus ancien, éventuellement pour un seul rendez-vous.</summary>
    Task<ApiResult<PaymentListing>> ListMineAsync(Guid? appointmentId = null, int page = 1, CancellationToken cancellationToken = default);
}

/// <summary>Adaptateur de <see cref="IPaymentApi"/> sur le client d'API généré (Kiota).</summary>
public sealed class PaymentApi : IPaymentApi
{
    /// <summary>Nombre de paiements demandés par page (maximum accepté par le serveur).</summary>
    public const int PageSize = 100;

    private readonly HealthyApiClient _client;

    /// <summary>Crée l'adaptateur sur le client d'API.</summary>
    public PaymentApi(HealthyApiClient client) => _client = client;

    /// <inheritdoc />
    public Task<ApiResult<PaymentModel>> InitiateAsync(Guid appointmentId, string channel, string? payerPhone, Guid idempotencyKey, CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync(async () => ToModel(await _client.Api.V1.Payments.PostAsync(
            new PaymentInput { AppointmentId = appointmentId, Channel = ChannelOf(channel), PayerPhone = payerPhone },
            ApiCalls.WithKey(idempotencyKey),
            cancellationToken) ?? new Payment()));

    /// <inheritdoc />
    public Task<ApiResult<PaymentListing>> ListMineAsync(Guid? appointmentId = null, int page = 1, CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync(async () =>
        {
            var result = await _client.Api.V1.Payments.Mine.GetAsync(
                configuration =>
                {
                    configuration.QueryParameters.AppointmentId = appointmentId;
                    configuration.QueryParameters.Page = page;
                    configuration.QueryParameters.PageSize = PageSize;
                },
                cancellationToken);
            var items = (result?.Items ?? []).Select(ToModel).ToList();
            return new PaymentListing(items, result?.TotalCount ?? items.Count);
        });

    private static PaymentChannel ChannelOf(string channel) => channel switch
    {
        PaymentChannels.Orange => PaymentChannel.Orange,
        PaymentChannels.Mtn => PaymentChannel.Mtn,
        PaymentChannels.Moov => PaymentChannel.Moov,
        PaymentChannels.Wave => PaymentChannel.Wave,
        PaymentChannels.Card => PaymentChannel.Card,
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, "Unknown payment channel."),
    };

    private static PaymentModel ToModel(Payment payment) => new()
    {
        Id = payment.Id ?? Guid.Empty,
        AppointmentId = payment.AppointmentId ?? Guid.Empty,
        AppointmentCode = payment.AppointmentCode ?? string.Empty,
        AmountXof = payment.AmountXof ?? 0,
        Channel = payment.Channel?.ToString().ToLowerInvariant() ?? string.Empty,
        Status = payment.Status?.ToString().ToLowerInvariant() ?? string.Empty,
        FailureReason = payment.FailureReason?.ToString().ToLowerInvariant(),
        PayerPhoneMasked = payment.PayerPhoneMasked,
        RedirectUrl = payment.RedirectUrl,
        CreatedAt = payment.CreatedAt ?? default,
        RefundedAmountXof = payment.RefundedAmountXof ?? 0,
        ReservedRefundXof = payment.Refunds?.Where(r => r.Status != Refund_status.Failed).Sum(r => r.AmountXof ?? 0) ?? 0,
    };
}
