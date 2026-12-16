namespace Healthy.Notification.Application.Sms;

/// <summary>
/// Port d'envoi de SMS (DAT § 10, D8). Adaptateurs : simulateur qui dépose chaque SMS dans Mailpit (<c>Sms:Provider</c> = <c>Mailpit</c>, défaut) et simulateur en mémoire
/// (<c>Simulator</c>, tests, refusé en Production). <b>Aucun adaptateur HTTP</b> d'agrégateur à l'itération 13 (contrat inconnu, point ouvert 3).
/// Une exception signale un échec : le message d'intégration est repris puis placé en file morte.
/// </summary>
public interface ISmsSender
{
    /// <summary>Envoie un SMS.</summary>
    Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default);
}
