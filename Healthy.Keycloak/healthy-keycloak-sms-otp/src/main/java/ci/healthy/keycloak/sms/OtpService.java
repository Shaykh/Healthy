package ci.healthy.keycloak.sms;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.time.Clock;
import java.time.Duration;
import java.time.Instant;
import java.util.HexFormat;
import java.util.Map;
import java.util.function.Supplier;
import org.jboss.logging.Logger;

/**
 * Envoi et vérification des codes à usage unique (RG-002), sans dépendance à Keycloak.
 *
 * <p>Les compteurs d'envois et les codes vivent dans un {@link OtpStateStore} à durée de vie bornée (5 minutes pour un
 * code). Le code n'y est pas stocké en clair, mais seulement son empreinte SHA-256 avec le numéro. <strong>Cette empreinte
 * n'est pas une protection</strong> : le numéro est connu et l'espace des codes ne compte que 10^6 valeurs, donc quiconque
 * lit l'entrée retrouve le code en une fraction de seconde (REV-11-010). La protection réelle est la durée de vie
 * bornée et le caractère interne du stockage (cache de Keycloak, sans accès externe). Aucun code n'est écrit dans un
 * journal.</p>
 *
 * <p>La vérification consomme l'entrée de façon exclusive ({@link OtpStateStore#take(String)}) : la limite de 3 essais
 * tient même avec des vérifications simultanées, une requête qui trouve l'entrée déjà prise reçoit {@link Expired}
 * (REV-11-003).</p>
 */
public final class OtpService {

    /** Résultat d'une demande de code. */
    public sealed interface SendResult permits Sent, RateLimited {
    }

    /** Code envoyé. */
    public record Sent() implements SendResult {
    }

    /** Limite d'envois atteinte : nouvel essai possible à {@code retryAt}. */
    public record RateLimited(Instant retryAt) implements SendResult {
    }

    /** Résultat d'une vérification. */
    public sealed interface VerifyResult permits Valid, Wrong, TooManyAttempts, Expired {
    }

    /** Code correct. */
    public record Valid() implements VerifyResult {
    }

    /** Code erroné ; il reste {@code remainingAttempts} essais. */
    public record Wrong(int remainingAttempts) implements VerifyResult {
    }

    /** Trois essais erronés : un nouveau code est exigé. */
    public record TooManyAttempts() implements VerifyResult {
    }

    /** Code expiré (plus de 5 minutes) ou jamais demandé. */
    public record Expired() implements VerifyResult {
    }

    private static final Logger LOG = Logger.getLogger(OtpService.class);
    private static final String SENDS_PREFIX = "healthy-sms-otp:sends:";
    private static final String CODE_PREFIX = "healthy-sms-otp:code:";
    private static final String ADDRESS_PREFIX = "healthy-sms-otp:ip:";
    private static final String GLOBAL_KEY = "healthy-sms-otp:global";

    private final OtpPolicy policy;
    private final OtpStateStore store;
    private final SmsSender sender;
    private final Clock clock;
    private final Supplier<String> codeSupplier;

    public OtpService(OtpPolicy policy, OtpStateStore store, SmsSender sender, Clock clock, Supplier<String> codeSupplier) {
        this.policy = policy;
        this.store = store;
        this.sender = sender;
        this.clock = clock;
        this.codeSupplier = codeSupplier;
    }

    /** Envoie un nouveau code sans connaître l'adresse du client : seuls les plafonds du numéro et global s'appliquent. */
    public SendResult requestCode(String phone) {
        return requestCode(phone, null);
    }

    /**
     * Envoie un nouveau code, sauf si une limite est atteinte : plafond global horaire, plafond par adresse IP du client
     * ({@code clientAddress}, ignoré s'il est nul) puis limite par numéro (RG-002). Les compteurs global et par adresse ne
     * sont consommés que lorsque le SMS part (REV-11-011).
     */
    public SendResult requestCode(String phone, String clientAddress) {
        var now = clock.instant();
        var globalRetry = windowRetryAt(GLOBAL_KEY, policy.maxSendsGlobal(), now);
        if (globalRetry != null) {
            LOG.info("SMS OTP global hourly ceiling reached");
            return new RateLimited(globalRetry);
        }
        var addressKey = clientAddress == null ? null : ADDRESS_PREFIX + clientAddress;
        var addressRetry = addressKey == null ? null : windowRetryAt(addressKey, policy.maxSendsPerAddress(), now);
        if (addressRetry != null) {
            LOG.info("SMS OTP per-address ceiling reached");
            return new RateLimited(addressRetry);
        }
        var sendsKey = SENDS_PREFIX + phone;
        var sends = store.get(sendsKey).orElse(null);

        long count = 0;
        Instant windowStart = now;
        if (sends != null) {
            var blockedUntil = Instant.ofEpochSecond(Long.parseLong(sends.getOrDefault("blockedUntil", "0")));
            if (now.isBefore(blockedUntil)) {
                return new RateLimited(blockedUntil);
            }
            var storedStart = Instant.ofEpochSecond(Long.parseLong(sends.get("windowStart")));
            if (now.isBefore(storedStart.plus(policy.sendWindow()))) {
                count = Long.parseLong(sends.get("count"));
                windowStart = storedStart;
            }
        }

        if (count >= policy.maxSendsPerWindow()) {
            var blockedUntil = now.plus(policy.blockDuration());
            store.put(sendsKey, policy.blockDuration(), Map.of(
                    "count", Long.toString(count),
                    "windowStart", Long.toString(windowStart.getEpochSecond()),
                    "blockedUntil", Long.toString(blockedUntil.getEpochSecond())));
            LOG.infof("SMS OTP send limit reached for %s", PhoneNumber.mask(phone));
            return new RateLimited(blockedUntil);
        }

        store.put(sendsKey, remaining(windowStart.plus(policy.sendWindow()), now), Map.of(
                "count", Long.toString(count + 1),
                "windowStart", Long.toString(windowStart.getEpochSecond())));

        incrementWindow(GLOBAL_KEY, now);
        if (addressKey != null) {
            incrementWindow(addressKey, now);
        }

        var code = codeSupplier.get();
        store.put(CODE_PREFIX + phone, policy.codeLifetime(), Map.of(
                "hash", hash(phone, code),
                "attempts", "0",
                "expiresAt", Long.toString(now.plus(policy.codeLifetime()).getEpochSecond())));
        sender.send(phone, "Seneya : votre code de connexion est " + code + ". Il est valable "
                + policy.codeLifetime().toMinutes() + " minutes.");
        LOG.infof("SMS OTP sent to %s", PhoneNumber.mask(phone));
        return new Sent();
    }

    /** Vérifie un code saisi. */
    public VerifyResult verify(String phone, String code) {
        var now = clock.instant();
        var key = CODE_PREFIX + phone;
        // Consommation exclusive : une seule requête concurrente évalue le code ; l'entrée n'est réécrite que si un essai reste.
        var entry = store.take(key).orElse(null);
        if (entry == null || !now.isBefore(Instant.ofEpochSecond(Long.parseLong(entry.get("expiresAt"))))) {
            return new Expired();
        }

        var matches = MessageDigest.isEqual(
                entry.get("hash").getBytes(StandardCharsets.US_ASCII),
                hash(phone, code == null ? "" : code.trim()).getBytes(StandardCharsets.US_ASCII));
        if (matches) {
            return new Valid();
        }

        int attempts = Integer.parseInt(entry.get("attempts")) + 1;
        if (attempts >= policy.maxAttempts()) {
            LOG.infof("SMS OTP attempts exhausted for %s", PhoneNumber.mask(phone));
            return new TooManyAttempts();
        }
        store.put(key, remaining(Instant.ofEpochSecond(Long.parseLong(entry.get("expiresAt"))), now), Map.of(
                "hash", entry.get("hash"),
                "attempts", Integer.toString(attempts),
                "expiresAt", entry.get("expiresAt")));
        return new Wrong(policy.maxAttempts() - attempts);
    }

    /** Fin de la fenêtre si le plafond {@code max} est atteint dans la fenêtre courante de la clé, sinon {@code null}. */
    private Instant windowRetryAt(String key, int max, Instant now) {
        var entry = store.get(key).orElse(null);
        if (entry == null) {
            return null;
        }
        var end = Instant.ofEpochSecond(Long.parseLong(entry.get("windowStart"))).plus(policy.sendWindow());
        return now.isBefore(end) && Long.parseLong(entry.get("count")) >= max ? end : null;
    }

    private void incrementWindow(String key, Instant now) {
        var entry = store.get(key).orElse(null);
        long count = 1;
        var start = now;
        if (entry != null) {
            var storedStart = Instant.ofEpochSecond(Long.parseLong(entry.get("windowStart")));
            if (now.isBefore(storedStart.plus(policy.sendWindow()))) {
                count = Long.parseLong(entry.get("count")) + 1;
                start = storedStart;
            }
        }
        store.put(key, remaining(start.plus(policy.sendWindow()), now), Map.of(
                "count", Long.toString(count),
                "windowStart", Long.toString(start.getEpochSecond())));
    }

    private static Duration remaining(Instant end, Instant now) {
        var left = Duration.between(now, end);
        return left.isNegative() || left.isZero() ? Duration.ofSeconds(1) : left;
    }

    private static String hash(String phone, String code) {
        try {
            var digest = MessageDigest.getInstance("SHA-256");
            return HexFormat.of().formatHex(digest.digest((phone + ":" + code).getBytes(StandardCharsets.UTF_8)));
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException("SHA-256 is not available", e);
        }
    }
}
