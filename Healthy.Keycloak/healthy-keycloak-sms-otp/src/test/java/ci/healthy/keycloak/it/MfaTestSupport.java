package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.time.Duration;
import java.util.List;
import java.util.UUID;
import java.util.regex.Pattern;
import javax.crypto.Mac;
import javax.crypto.spec.SecretKeySpec;
import org.keycloak.representations.idm.CredentialRepresentation;
import org.keycloak.representations.idm.UserRepresentation;

/** Comptes, TOTP, e-mails et étapes de connexion partagés par les tests du realm {@code professionals} (itération 16, D15, D16). */
final class MfaTestSupport {

    static final String PRO_REDIRECT = "http://localhost:4202/callback";
    static final String PASSWORD = "pro-dev-password";

    private static final ObjectMapper JSON = new ObjectMapper();
    private static final Pattern TOTP_SECRET = Pattern.compile("name=\"totpSecret\" value=\"([^\"]+)\"");

    private MfaTestSupport() {
    }

    /** Navigateur neuf du portail pro. */
    static OidcBrowser proBrowser() {
        return new OidcBrowser("professionals", "healthy-pro-web", PRO_REDIRECT);
    }

    /** Compte vérifié propre au test ; {@code mfaRequired} lui donne le rôle qui exige le second facteur. */
    static String createUser(boolean mfaRequired) {
        var username = "mfa-" + UUID.randomUUID() + "@example.test";
        var user = new UserRepresentation();
        user.setUsername(username);
        user.setEmail(username);
        user.setEmailVerified(true);
        user.setFirstName("Mfa");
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
        if (mfaRequired) {
            realm.users().get(userId(username)).roles().realmLevel().add(List.of(realm.roles().get("mfa_required").toRepresentation()));
        }
        return username;
    }

    static String userId(String username) {
        return KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals").users().searchByUsername(username, true).get(0).getId();
    }

    /** Types des identifiants enregistrés du compte. */
    static List<String> credentialTypes(String username) {
        return KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals").users().get(userId(username)).credentials().stream()
                .map(CredentialRepresentation::getType).toList();
    }

    /** Donne à un compte non {@code mfa_required} un TOTP facultatif par l'action requise de Keycloak et renvoie son secret. */
    static String configureTotp(String username) throws Exception {
        var user = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals").users().get(userId(username));
        var representation = user.toRepresentation();
        representation.setRequiredActions(List.of("CONFIGURE_TOTP"));
        user.update(representation);
        var browser = proBrowser();
        var page = password(browser, username);
        var secret = totpSecret(page);
        enrolTotp(browser, page, secret);
        return secret;
    }

    /** Saisit l'identifiant et le mot de passe sur la page de connexion. */
    static OidcBrowser.Page password(OidcBrowser browser, String username) throws Exception {
        browser.start();
        return browser.submit(OidcBrowser.fields("username", username, "password", PASSWORD, "credentialId", ""));
    }

    static String totpSecret(OidcBrowser.Page enrolmentPage) {
        var matcher = TOTP_SECRET.matcher(enrolmentPage.body());
        assertThat(matcher.find()).as("TOTP enrolment page").isTrue();
        return matcher.group(1);
    }

    /** Enrôle le TOTP sur la page d'enrôlement affichée. */
    static OidcBrowser.Page enrolTotp(OidcBrowser browser, OidcBrowser.Page page, String secret) throws Exception {
        return browser.submit(OidcBrowser.fields("totp", totp(secret), "totpSecret", secret, "userLabel", "Téléphone"));
    }

    /**
     * Code TOTP de la politique par défaut du realm (HmacSHA1, 6 chiffres, période de 30 s), secret brut en UTF-8 comme Keycloak.
     * Keycloak refuse un code déjà utilisé : une seconde saisie dans la même période prend {@link #nextTotp}.
     */
    static String totp(String secret) throws Exception {
        return code(secret, System.currentTimeMillis() / 1000 / 30);
    }

    /** Code de la période suivante, accepté par la fenêtre de tolérance du realm et différent de celui de l'enrôlement. */
    static String nextTotp(String secret) throws Exception {
        return code(secret, System.currentTimeMillis() / 1000 / 30 + 1);
    }

    private static String code(String secret, long counter) throws Exception {
        var mac = Mac.getInstance("HmacSHA1");
        mac.init(new SecretKeySpec(secret.getBytes(StandardCharsets.UTF_8), "HmacSHA1"));
        var hash = mac.doFinal(ByteBuffer.allocate(8).putLong(counter).array());
        var offset = hash[hash.length - 1] & 0xf;
        var binary = ((hash[offset] & 0x7f) << 24) | ((hash[offset + 1] & 0xff) << 16) | ((hash[offset + 2] & 0xff) << 8)
                | (hash[offset + 3] & 0xff);
        return String.format("%06d", binary % 1_000_000);
    }

    /** Lien contenu dans le dernier e-mail envoyé à l'adresse (attente de 30 s au plus). */
    static String awaitLinkSentTo(String email) throws Exception {
        var http = HttpClient.newHttpClient();
        var deadline = System.nanoTime() + Duration.ofSeconds(30).toNanos();
        while (System.nanoTime() < deadline) {
            var list = get(http, "/api/v1/messages");
            for (var message : list.path("messages")) {
                for (var to : message.path("To")) {
                    if (email.equalsIgnoreCase(to.path("Address").asText())) {
                        var text = get(http, "/api/v1/message/" + message.path("ID").asText()).path("Text").asText();
                        var matcher = Pattern.compile("https?://\\S+login-actions/action-token\\S+").matcher(text);
                        assertThat(matcher.find()).as("action token link").isTrue();
                        return matcher.group();
                    }
                }
            }
            Thread.sleep(500);
        }
        throw new AssertionError("No e-mail received by Mailpit for " + email);
    }

    private static JsonNode get(HttpClient http, String path) throws Exception {
        var request = HttpRequest.newBuilder(URI.create(KeycloakFixture.mailpitUrl() + path)).GET().build();
        return JSON.readTree(http.send(request, HttpResponse.BodyHandlers.ofString()).body());
    }
}
