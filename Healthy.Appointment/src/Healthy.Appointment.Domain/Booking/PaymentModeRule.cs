using Healthy.Appointment.Domain.Agenda;

namespace Healthy.Appointment.Domain.Booking;

/// <summary>Nature du montant demandé en ligne (D5, noms du contrat <c>OnlineAmountKind</c>).</summary>
public static class OnlineAmountKind
{
    /// <summary>Acompte de l'acte ou pourcentage de l'établissement.</summary>
    public const string Deposit = "deposit";

    /// <summary>Tarif entier.</summary>
    public const string FullFee = "full_fee";
}

/// <summary>Montant à payer en ligne et sa nature, figés sur le rendez-vous à la réservation (D5).</summary>
public sealed record OnlineCharge(int AmountXof, string Kind);

/// <summary>Modes de paiement proposés pour un acte (D6) et montant en ligne, présent quand <c>online</c> est proposé.</summary>
public sealed record PaymentOffer(IReadOnlyList<string> Modes, OnlineCharge? Online)
{
    /// <summary>Au moins un mode est proposé : l'acte est réservable.</summary>
    public bool Any => Modes.Count > 0;
}

/// <summary>
/// <b>Règle unique</b> des modes et du montant (RG-060, D5, D6), partagée par la réservation, les créneaux libres, la prochaine disponibilité et les conditions de réservation.
/// </summary>
public static class PaymentModeRule
{
    /// <summary>
    /// Montant à payer en ligne : l'acompte de l'acte s'il est positif ; sinon le pourcentage de l'établissement appliqué au tarif, arrondi au franc supérieur ; sinon le tarif entier ;
    /// jamais plus que le tarif. <see langword="null"/> quand le montant n'est pas positif (acte gratuit). Arithmétique entière.
    /// </summary>
    public static OnlineCharge? Charge(int feeXof, int depositXof, int depositPercent)
    {
        OnlineCharge charge;
        if (depositXof > 0)
            charge = new OnlineCharge(Math.Min(depositXof, feeXof), OnlineAmountKind.Deposit);
        else if (depositPercent > 0)
            charge = new OnlineCharge((int)Math.Min(((long)feeXof * depositPercent + 99) / 100, feeXof), OnlineAmountKind.Deposit);
        else
            charge = new OnlineCharge(feeXof, OnlineAmountKind.FullFee);

        return charge.AmountXof > 0 ? charge : null;
    }

    /// <summary>
    /// Modes proposés : <c>online</c> si le paiement en ligne est activé et le montant positif ; <c>on_site</c> si l'établissement l'autorise, même avec un acompte. Sans paramètres reçus :
    /// sur place autorisé, aucun pourcentage.
    /// </summary>
    public static PaymentOffer For(int feeXof, int depositXof, BookingSettings? settings, bool onlinePaymentEnabled)
    {
        var online = onlinePaymentEnabled ? Charge(feeXof, depositXof, settings?.DepositPercent ?? 0) : null;
        List<string> modes = [];
        if (online is not null)
            modes.Add(AppointmentPaymentMode.Online);
        if (settings?.OnSitePaymentAllowed ?? true)
            modes.Add(AppointmentPaymentMode.OnSite);
        return new PaymentOffer(modes, online);
    }
}
