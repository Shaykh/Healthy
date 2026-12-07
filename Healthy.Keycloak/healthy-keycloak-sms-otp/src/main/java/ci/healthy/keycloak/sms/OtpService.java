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
 * <p>Les compteurs d'envois et les codes (empreinte SHA-256 du numéro et du code, jamais le code en clair) vivent dans un
 * {@link OtpStateStore} à durée de vie bornée. Aucun code n'est écrit dans un journal.</p>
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

    /** Envoie un nouveau code, sauf si la limite d'envois par heure est atteinte. */
    public SendResult requestCode(String phone) {
        var now = clock.instant();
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
        var entry = store.get(key).orElse(null);
        if (entry == null || !now.isBefore(Instant.ofEpochSecond(Long.parseLong(entry.get("expiresAt"))))) {
            store.remove(key);
            return new Expired();
        }

        var matches = MessageDigest.isEqual(
                entry.get("hash").getBytes(StandardCharsets.US_ASCII),
                hash(phone, code == null ? "" : code.trim()).getBytes(StandardCharsets.US_ASCII));
        if (matches) {
            store.remove(key);
            return new Valid();
        }

        int attempts = Integer.parseInt(entry.get("attempts")) + 1;
        if (attempts >= policy.maxAttempts()) {
            store.remove(key);
            LOG.infof("SMS OTP attempts exhausted for %s", PhoneNumber.mask(phone));
            return new TooManyAttempts();
        }
        store.put(key, remaining(Instant.ofEpochSecond(Long.parseLong(entry.get("expiresAt"))), now), Map.of(
                "hash", entry.get("hash"),
                "attempts", Integer.toString(attempts),
                "expiresAt", entry.get("expiresAt")));
        return new Wrong(policy.maxAttempts() - attempts);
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
