using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Domain;

/// <summary>
/// Projection des rendez-vous à payer (D3), alimentée par <c>appointment.payment-requested</c> et <c>appointment.cancelled.v2</c>, dans un ordre quelconque : une annulation
/// reçue la première crée la ligne, non payable, que la demande de paiement complète sans la rouvrir.
/// </summary>
public sealed class PayableAppointment : IEstablishmentScoped, IPatientScoped
{
    private PayableAppointment()
    {
    }

    public Guid AppointmentId { get; private set; }

    public Guid EstablishmentId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public Guid PatientId { get; private set; }

    public Guid BookedByPatientId { get; private set; }

    /// <summary>Montant à payer en ligne ; 0 tant que la demande de paiement n'est pas arrivée.</summary>
    public int AmountXof { get; private set; }

    public DateTime? ExpiresAt { get; private set; }

    public DateTime? CancelledAt { get; private set; }

    public bool IsCancelled => CancelledAt is not null;

    public bool IsPayableAt(DateTime now) => !IsCancelled && AmountXof > 0 && ExpiresAt > now;

    public static PayableAppointment Create(Guid appointmentId, Guid establishmentId, string code, Guid patientId, Guid bookedByPatientId) => new()
    {
        AppointmentId = appointmentId,
        EstablishmentId = establishmentId,
        Code = code,
        PatientId = patientId,
        BookedByPatientId = bookedByPatientId
    };

    public void RequestPayment(int amountXof, DateTime expiresAt)
    {
        AmountXof = amountXof;
        ExpiresAt = expiresAt;
    }

    public void Cancel(DateTime at) => CancelledAt ??= at;
}
