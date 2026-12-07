package ci.healthy.keycloak.sms;

import java.util.Optional;
import java.util.regex.Pattern;

/** Numéro de téléphone ivoirien (RG-001) : {@code +225} suivi de 10 chiffres, normalisé en E.164. */
public final class PhoneNumber {

    private static final Pattern SEPARATORS = Pattern.compile("[\\s.\\-()]");
    private static final Pattern IVORIAN = Pattern.compile("^(?:\\+|00)225(\\d{10})$");

    private PhoneNumber() {
    }

    /**
     * Normalise une saisie en E.164.
     *
     * @param raw saisie de l'utilisateur (espaces, points et tirets tolérés ; préfixe {@code +225} ou {@code 00225})
     * @return le numéro E.164, ou vide si la saisie n'est pas un numéro ivoirien valide
     */
    public static Optional<String> normalize(String raw) {
        if (raw == null) {
            return Optional.empty();
        }
        var compact = SEPARATORS.matcher(raw).replaceAll("");
        var matcher = IVORIAN.matcher(compact);
        return matcher.matches() ? Optional.of("+225" + matcher.group(1)) : Optional.empty();
    }

    /** Masque un numéro pour un journal : seuls l'indicatif et les deux derniers chiffres sont conservés. */
    public static String mask(String phone) {
        if (phone == null || phone.length() < 6) {
            return "***";
        }
        return phone.substring(0, 4) + "*".repeat(phone.length() - 6) + phone.substring(phone.length() - 2);
    }
}
