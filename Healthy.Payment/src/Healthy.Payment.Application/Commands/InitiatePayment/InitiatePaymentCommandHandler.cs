using Healthy.Payment.Application.DTOs;
using Healthy.Payment.Application.Ports;
using Healthy.Payment.Application.Services;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Payment.Application.Commands.InitiatePayment;

/// <summary>
/// Trois temps (arbitrage 1) : la transaction <c>initiated</c> est validée, l'agrégateur est appelé hors transaction, puis le résultat est enregistré. Un agrégateur
/// injoignable laisse la transaction <c>initiated</c>, vérifiée par le rattrapage.
/// </summary>
public sealed class InitiatePaymentCommandHandler(
    ICurrentUser user,
    IAccessGuard guard,
    IPaymentRepository payments,
    IRefundRepository refunds,
    IPayableAppointmentRepository appointments,
    IPaymentProvider provider,
    IPaymentTransactionRunner runner,
    IPaymentSystemAccess systemAccess,
    IEstablishmentContextAccessor context,
    IOutboxWriter outbox,
    IOptions<PaymentOptions> options,
    PaymentMetrics metrics,
    TimeProvider clock,
    ILogger<InitiatePaymentCommandHandler> logger) : ICommandHandler<InitiatePaymentCommand, Result<PaymentResponse>>
{
    /// <summary>Délai de chacune des deux étapes de la soumission (réponse de l'agrégateur, puis son enregistrement), indépendant de la requête.</summary>
    private static readonly TimeSpan SubmissionTimeout = TimeSpan.FromSeconds(30);

    public async Task<Result<PaymentResponse>> HandleAsync(InitiatePaymentCommand command, CancellationToken cancellationToken)
    {
        if (user.PatientId is null)
            return Fail(PaymentErrors.AppointmentNotFound());
        if (!Wire.TryParseChannel(command.Channel, out var channel))
            return Fail(PaymentErrors.InvalidRequest("The channel is unknown."));

        var phone = channel == PaymentChannel.Card ? null : command.PayerPhone?.Trim();
        if (channel != PaymentChannel.Card && !PhoneNumbers.IsValid(phone))
            return Fail(PaymentErrors.InvalidRequest("A valid payer phone number (E.164) is required for this channel."));

        PayableAppointment? known;
        using (systemAccess.Begin(PaymentSystemReason.OwnershipCheck))
            known = await appointments.GetAsync(command.AppointmentId, cancellationToken);
        if (known is null)
            return Fail(PaymentErrors.AppointmentNotReady());
        if ((await guard.IsSelfOrGuardianAsync(known.PatientId, cancellationToken)).IsFailure)
            return Fail(PaymentErrors.AppointmentNotFound());

        using var scope = context.Use(known.EstablishmentId, known.PatientId);

        var created = await runner.RunAsync(command.AppointmentId, async ct =>
        {
            var appointment = await appointments.GetAsync(command.AppointmentId, ct);
            if (appointment is null)
                return Result.Failure<Guid>(PaymentErrors.AppointmentNotReady());

            var existing = await payments.ListByAppointmentAsync(command.AppointmentId, ct);
            if (existing.Any(p => p.Status is PaymentStatus.Succeeded or PaymentStatus.Refunded))
                return Result.Failure<Guid>(PaymentErrors.AlreadyPaid());

            var now = clock.GetUtcNow().UtcDateTime;
            if (!appointment.IsPayableAt(now))
                return Result.Failure<Guid>(PaymentErrors.AppointmentNotPayable());
            if (existing.Any(p => p.IsOpen))
                return Result.Failure<Guid>(PaymentErrors.AlreadyInProgress());

            var payment = PaymentTransaction.Initiate(
                appointment.AppointmentId, appointment.Code, appointment.EstablishmentId, appointment.PatientId, appointment.BookedByPatientId,
                appointment.AmountXof, channel, phone is null ? null : PhoneNumbers.Mask(phone), provider.Code, now);
            payments.Add(payment);
            return Result.Success(payment.Id);
        }, cancellationToken);

        if (created.IsFailure)
            return Fail(created.Error);

        metrics.Initiated.Add(1);
        await SubmitAsync(created.Value, command.AppointmentId, phone);

        var result = await payments.GetAsync(created.Value, cancellationToken);
        var related = await refunds.ListByPaymentsAsync([created.Value], cancellationToken);
        return Result.Success(result!.ToResponse(related, PaymentAudience.Patient));
    }

    /// <summary>
    /// Une fois la transaction <c>initiated</c> validée, la soumission ne dépend plus de la requête : un client déconnecté ne doit pas faire perdre la référence
    /// d'un paiement accepté. Sans réponse dans le délai, la transaction reste <c>initiated</c> et le rattrapage la vérifie.
    /// </summary>
    private async Task SubmitAsync(Guid paymentId, Guid appointmentId, string? phone)
    {
        ProviderInitiation initiation;
        using (var call = new CancellationTokenSource(SubmissionTimeout, clock))
        {
            try
            {
                var snapshot = (await payments.GetAsync(paymentId, call.Token))!;
                initiation = await provider.InitiateAsync(
                    new ProviderInitiationRequest(snapshot.Id, snapshot.AmountXof, snapshot.Channel, phone, snapshot.CreatedAt), call.Token);
            }
            catch (Exception ex) when (ex is ProviderUnavailableException or OperationCanceledException)
            {
                logger.LogWarning(ex, "The payment provider is unavailable; payment {PaymentId} stays initiated.", paymentId);
                return;
            }
        }

        // Délai propre : une réponse arrivée au bout du premier doit encore pouvoir être enregistrée.
        using var recording = new CancellationTokenSource(SubmissionTimeout, clock);
        await runner.RunAsync(appointmentId, async ct =>
        {
            var payment = await payments.GetAsync(paymentId, ct);
            if (payment is null)
                return false;
            if (payment.Status != PaymentStatus.Initiated)
            {
                // Le rattrapage ou une notification a devancé la réponse : seule la référence manque peut-être.
                if (initiation.ProviderReference is { } known)
                    payment.AttachProviderReference(known);
                return true;
            }

            var now = clock.GetUtcNow().UtcDateTime;
            var redirectRefused = initiation.RedirectUrl is { } url && !IsAllowedRedirect(url);
            if (redirectRefused)
                logger.LogWarning("The redirect URL of payment {PaymentId} targets a host that is not allowed.", payment.Id);

            if (initiation.Accepted && !redirectRefused && initiation.ProviderReference is { } reference)
            {
                payment.Accept(reference, initiation.RedirectUrl, TransitionSource.Request, now);
                return true;
            }

            if (initiation.ProviderReference is { } refused)
                payment.AttachProviderReference(refused);
            payment.Fail(redirectRefused ? PaymentFailureReason.ProviderError : initiation.Reason ?? PaymentFailureReason.Declined, TransitionSource.Request, now);
            metrics.Failed.Add(1);
            await outbox.EnqueueAsync("payment.failed", PaymentSettlement.FailedEvent(payment), ct);
            return true;
        }, recording.Token);
    }

    private bool IsAllowedRedirect(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)
        && options.Value.AllowedRedirectHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);

    private static Result<PaymentResponse> Fail(Error error) => Result.Failure<PaymentResponse>(error);
}
