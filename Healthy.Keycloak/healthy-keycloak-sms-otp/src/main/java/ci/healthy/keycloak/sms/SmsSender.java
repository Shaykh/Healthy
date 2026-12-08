package ci.healthy.keycloak.sms;

/** Port d'envoi de SMS (D4) : l'agrégateur réel et le simulateur l'implémentent. */
public interface SmsSender {

    /**
     * Envoie un message.
     *
     * @param phone   numéro E.164 du destinataire
     * @param message texte du message (contient le code : ne jamais le journaliser)
     */
    void send(String phone, String message);
}
