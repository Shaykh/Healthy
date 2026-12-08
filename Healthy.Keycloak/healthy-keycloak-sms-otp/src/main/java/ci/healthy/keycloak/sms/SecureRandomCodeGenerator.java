package ci.healthy.keycloak.sms;

import java.security.SecureRandom;
import java.util.function.Supplier;

/** Génère un code numérique de longueur fixe avec un générateur cryptographique. */
public final class SecureRandomCodeGenerator implements Supplier<String> {

    private final SecureRandom random;
    private final int length;

    public SecureRandomCodeGenerator(SecureRandom random, int length) {
        this.random = random;
        this.length = length;
    }

    @Override
    public String get() {
        var code = new StringBuilder(length);
        for (int i = 0; i < length; i++) {
            code.append(random.nextInt(10));
        }
        return code.toString();
    }
}
