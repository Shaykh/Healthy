package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import dasniko.testcontainers.keycloak.KeycloakContainer;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import org.junit.jupiter.api.Test;

/**
 * Sans activation explicite du simulateur (REV-11-001), la ressource {@code sms-simulator} n'existe pas : un conteneur
 * démarré sans l'option {@code spi-sms-sender-simulator-enabled} ne sert aucun code.
 */
class SimulatorDisabledIT {

    @Test
    void Given_SimulatorNotExplicitlyEnabled_When_ReadingMessages_Then_ResourceAnswersNotFound() throws Exception {
        var image = System.getProperty("keycloak.image", "quay.io/keycloak/keycloak:26.8.4");
        try (var keycloak = new KeycloakContainer(image)
                .withProviderClassesFrom("target/classes")
                .withRealmImportFiles("/realm-patients.json")
                .withEnv("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
                .withEnv("KC_BOOTSTRAP_ADMIN_PASSWORD", "admin")) {
            keycloak.start();
            var base = keycloak.getAuthServerUrl();
            base = base.endsWith("/") ? base.substring(0, base.length() - 1) : base;
            var request = HttpRequest.newBuilder(
                    URI.create(base + "/realms/patients/sms-simulator/messages?phone=%2B2250700000000")).GET().build();

            var response = HttpClient.newHttpClient().send(request, HttpResponse.BodyHandlers.ofString());

            assertThat(response.statusCode()).isEqualTo(404);
            assertThat(response.body()).doesNotContain("phone");
        }
    }
}
