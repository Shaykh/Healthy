package ci.healthy.keycloak.sms;

import java.time.Duration;

/**
 * Règles du code à usage unique (RG-002).
 *
 * @param codeLength        nombre de chiffres du code
 * @param codeLifetime      durée de validité d'un code
 * @param maxAttempts       essais autorisés par code
 * @param maxSendsPerWindow envois autorisés par fenêtre
 * @param sendWindow        durée de la fenêtre d'envois
 * @param blockDuration     durée du refus une fois la limite d'envois dépassée
 */
public record OtpPolicy(int codeLength, Duration codeLifetime, int maxAttempts, int maxSendsPerWindow, Duration sendWindow,
                        Duration blockDuration) {

    /** Valeurs de RG-002 : 6 chiffres, 5 minutes, 3 essais, 5 envois par heure, refus d'une heure au-delà. */
    public static OtpPolicy defaults() {
        return new OtpPolicy(6, Duration.ofMinutes(5), 3, 5, Duration.ofHours(1), Duration.ofHours(1));
    }
}
