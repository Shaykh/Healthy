package ci.healthy.keycloak.sms;

import java.time.Duration;

/**
 * Règles du code à usage unique (RG-002) et plafonds de lutte contre le pompage de SMS (REV-11-011).
 *
 * @param codeLength          nombre de chiffres du code
 * @param codeLifetime        durée de validité d'un code
 * @param maxAttempts         essais autorisés par code
 * @param maxSendsPerWindow   envois autorisés par numéro et par fenêtre
 * @param sendWindow          durée de la fenêtre d'envois
 * @param blockDuration       durée du refus une fois la limite d'envois d'un numéro dépassée
 * @param maxSendsPerAddress  envois autorisés par adresse IP du client et par fenêtre (tous numéros confondus)
 * @param maxSendsGlobal      envois autorisés par fenêtre pour l'ensemble du realm (plafond global horaire)
 */
public record OtpPolicy(int codeLength, Duration codeLifetime, int maxAttempts, int maxSendsPerWindow, Duration sendWindow,
                        Duration blockDuration, int maxSendsPerAddress, int maxSendsGlobal) {

    /** Plafond par défaut d'envois par numéro et par heure (RG-002). */
    public static final int DEFAULT_MAX_SENDS_PER_NUMBER = 5;

    /** Plafond par défaut d'envois par adresse IP et par heure. */
    public static final int DEFAULT_MAX_SENDS_PER_ADDRESS = 20;

    /** Plafond global par défaut d'envois par heure. */
    public static final int DEFAULT_MAX_SENDS_GLOBAL = 1000;

    /** Valeurs de RG-002 : 6 chiffres, 5 minutes, 3 essais, 5 envois par heure, refus d'une heure au-delà ; 20 envois par adresse IP et 1000 au total par heure. */
    public static OtpPolicy defaults() {
        return new OtpPolicy(6, Duration.ofMinutes(5), 3, DEFAULT_MAX_SENDS_PER_NUMBER, Duration.ofHours(1), Duration.ofHours(1),
                DEFAULT_MAX_SENDS_PER_ADDRESS, DEFAULT_MAX_SENDS_GLOBAL);
    }

    /** Copie de la politique avec d'autres plafonds d'envoi : par numéro, par adresse IP et global. */
    public OtpPolicy withSendCeilings(int perNumber, int perAddress, int global) {
        return new OtpPolicy(codeLength, codeLifetime, maxAttempts, perNumber, sendWindow, blockDuration, perAddress, global);
    }
}
