package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.time.Duration;
import java.util.UUID;
import org.junit.jupiter.api.Test;

/** Inscription libre d'un professionnel et e-mail de vérification reçu par Mailpit (itération 12, D7). */
class ProfessionalRegistrationIT {

    private static final ObjectMapper JSON = new ObjectMapper();
    private static final String PRO_REDIRECT = "http://localhost:4202/callback";

    @Test
    void Given_NewProfessional_When_Registering_Then_VerificationEmailReachesMailpitAndAccountHasProfessionalRole() throws Exception {
        var email = "kouassi-" + UUID.randomUUID() + "@example.test";
        var browser = new OidcBrowser("professionals", "healthy-pro-web", PRO_REDIRECT);
        var login = browser.start();

        var form = browser.openRegistration(login);
        assertThat(form.body()).contains("password-confirm");
        var result = browser.submit(OidcBrowser.fields(
                "email", email, "firstName", "Yao", "lastName", "Kouassi", "password", "Pro-Dev-Pass-1!", "password-confirm", "Pro-Dev-Pass-1!"));

        // verifyEmail : la connexion n'aboutit pas à l'application avant la vérification de l'adresse.
        assertThat(result.redirectsTo(PRO_REDIRECT)).isFalse();
        var message = awaitMessageTo(email);
        assertThat(message.get("Subject").asText()).isNotBlank();

        var realm = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals");
        var users = realm.users().searchByEmail(email, true);
        assertThat(users).hasSize(1);
        assertThat(users.get(0).isEmailVerified()).isFalse();
        // Le rôle « professional » est porté par le rôle par défaut du realm (composite).
        var roles = realm.users().get(users.get(0).getId()).roles().realmLevel().listAll();
        assertThat(roles).extracting(r -> r.getName()).contains("default-roles-professionals");
        // Les rôles effectifs (composites développés) portent « professional » : sans lui, la politique POL-140 refuse un professionnel qui vient de s'inscrire.
        var effective = realm.users().get(users.get(0).getId()).roles().realmLevel().listEffective();
        assertThat(effective).extracting(r -> r.getName()).contains("professional");
    }

    /** Interroge l'API de Mailpit jusqu'à 30 s : l'envoi du message est asynchrone. */
    private static JsonNode awaitMessageTo(String email) throws Exception {
        var http = HttpClient.newHttpClient();
        var deadline = System.nanoTime() + Duration.ofSeconds(30).toNanos();
        while (System.nanoTime() < deadline) {
            var request = HttpRequest.newBuilder(URI.create(KeycloakFixture.mailpitUrl() + "/api/v1/messages")).GET().build();
            var response = http.send(request, HttpResponse.BodyHandlers.ofString());
            for (var message : JSON.readTree(response.body()).path("messages")) {
                for (var to : message.path("To")) {
                    if (email.equalsIgnoreCase(to.path("Address").asText())) {
                        return message;
                    }
                }
            }
            Thread.sleep(500);
        }
        throw new AssertionError("No e-mail received by Mailpit for " + email);
    }
}
