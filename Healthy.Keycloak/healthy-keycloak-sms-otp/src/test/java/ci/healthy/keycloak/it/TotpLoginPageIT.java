package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.util.List;
import java.util.UUID;
import java.util.regex.Pattern;
import javax.crypto.Mac;
import javax.crypto.spec.SecretKeySpec;
import org.junit.jupiter.api.Test;
import org.keycloak.representations.idm.CredentialRepresentation;
import org.keycloak.representations.idm.UserRepresentation;

/**
 * Page du code TOTP du realm {@code professionals} (recette de l'itération 12, RCT-12-11) : après l'enrôlement, la connexion
 * suivante ne demandait qu'un « Code à usage unique », sans dire qu'il vient de l'application d'authentification.
 */
class TotpLoginPageIT {

    private static final String PRO_REDIRECT = "http://localhost:4202/callback";
    private static final String PASSWORD = "pro-dev-password";
    private static final Pattern TOTP_SECRET = Pattern.compile("name=\"totpSecret\" value=\"([^\"]+)\"");

    @Test
    void Given_AnEnrolledAdministrator_When_SigningInAgain_Then_TheCodePageNamesTheAuthenticatorApplication() throws Exception {
        var username = createMfaRequiredUser();

        // Première connexion : enrôlement de l'application TOTP (le code est calculé à partir du secret de la page).
        var enrolment = signIn(username);
        assertThat(enrolment.body()).contains("kc-totp-settings-form");
        var matcher = TOTP_SECRET.matcher(enrolment.browserPage().body());
        assertThat(matcher.find()).isTrue();
        var secret = matcher.group(1);
        var enrolled = enrolment.browser().submit(OidcBrowser.fields("totp", totp(secret), "totpSecret", secret, "userLabel", "Téléphone"));
        // Depuis l'itération 16 (D16), une clé d'accès est proposée après l'enrôlement : on la refuse, la connexion aboutit.
        var declined = enrolment.browser().submit(OidcBrowser.fields("cancel-aia", "true"));
        assertThat(enrolled.redirectsTo(PRO_REDIRECT)).isFalse();
        assertThat(declined.redirectsTo(PRO_REDIRECT)).isTrue();

        // Connexion suivante : page du code, en français (langue par défaut du realm).
        var codePage = signIn(username).body();

        assertThat(codePage).contains("kc-otp-login-form");
        assertThat(codePage).contains("votre application d’authentification");
        assertThat(codePage).contains("FreeOTP");
    }

    /** Compte vérifié avec le rôle {@code mfa_required} (TOTP exigé par le flux {@code pro-browser}), propre au test. */
    private static String createMfaRequiredUser() {
        var username = "totp-" + UUID.randomUUID() + "@example.test";
        var user = new UserRepresentation();
        user.setUsername(username);
        user.setEmail(username);
        user.setEmailVerified(true);
        user.setFirstName("Totp");
        user.setLastName("Test");
        user.setEnabled(true);
        var credential = new CredentialRepresentation();
        credential.setType(CredentialRepresentation.PASSWORD);
        credential.setValue(PASSWORD);
        credential.setTemporary(false);
        user.setCredentials(List.of(credential));
        var realm = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals");
        try (var created = realm.users().create(user)) {
            assertThat(created.getStatus()).isEqualTo(201);
        }
        var id = realm.users().searchByUsername(username, true).get(0).getId();
        realm.users().get(id).roles().realmLevel().add(List.of(realm.roles().get("mfa_required").toRepresentation()));
        return username;
    }

    private record SignIn(OidcBrowser browser, OidcBrowser.Page browserPage) {
        String body() {
            return browserPage.body();
        }
    }

    private static SignIn signIn(String username) throws Exception {
        var browser = new OidcBrowser("professionals", "healthy-pro-web", PRO_REDIRECT);
        browser.start();
        var page = browser.submit(OidcBrowser.fields("username", username, "password", PASSWORD, "credentialId", ""));
        return new SignIn(browser, page);
    }

    /** Code TOTP de la politique par défaut du realm (HmacSHA1, 6 chiffres, période de 30 s), secret brut en UTF-8 comme Keycloak. */
    private static String totp(String secret) throws Exception {
        var counter = System.currentTimeMillis() / 1000 / 30;
        var mac = Mac.getInstance("HmacSHA1");
        mac.init(new SecretKeySpec(secret.getBytes(StandardCharsets.UTF_8), "HmacSHA1"));
        var hash = mac.doFinal(ByteBuffer.allocate(8).putLong(counter).array());
        var offset = hash[hash.length - 1] & 0xf;
        var binary = ((hash[offset] & 0x7f) << 24) | ((hash[offset + 1] & 0xff) << 16) | ((hash[offset + 2] & 0xff) << 8)
                | (hash[offset + 3] & 0xff);
        return String.format("%06d", binary % 1_000_000);
    }
}
