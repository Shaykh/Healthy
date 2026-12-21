package ci.healthy.keycloak.it;

import dasniko.testcontainers.keycloak.KeycloakContainer;
import org.testcontainers.containers.GenericContainer;
import org.testcontainers.containers.Network;
import org.testcontainers.containers.wait.strategy.Wait;
import java.util.Set;
import java.util.concurrent.ConcurrentHashMap;

/**
 * Conteneur Keycloak partagé par les tests d'intégration : image épinglée (propriété {@code keycloak.image} de la POM),
 * fournisseur chargé depuis {@code target/classes}, realms du dépôt importés, simulateur SMS activé explicitement.
 * Un conteneur Mailpit (alias réseau {@code mailpit}, comme dans la pile) reçoit les e-mails du realm {@code professionals} (inscription, D7).
 */
final class KeycloakFixture {

    static final KeycloakContainer KEYCLOAK;
    static final Network NETWORK = Network.newNetwork();
    static final GenericContainer<?> MAILPIT;

    /** Codes lus par les tests : ils ne doivent apparaître dans aucun journal du conteneur. */
    static final Set<String> CODES_SEEN = ConcurrentHashMap.newKeySet();
    /** Numéros utilisés par les tests : ils ne doivent apparaître en clair dans aucun journal. */
    static final Set<String> PHONES_USED = ConcurrentHashMap.newKeySet();

    static {
        var image = System.getProperty("keycloak.image", "quay.io/keycloak/keycloak:26.8.3");
        var mailpitImage = System.getProperty("mailpit.image",
                "axllent/mailpit:v1.34.1@sha256:1c0beb8db617aa61841cfcbb166529a6c246f606059038e3b0bf08d609fbfb3d");
        MAILPIT = new GenericContainer<>(mailpitImage)
                .withNetwork(NETWORK)
                .withNetworkAliases("mailpit")
                .withExposedPorts(8025)
                .waitingFor(Wait.forHttp("/readyz").forPort(8025));
        MAILPIT.start();
        KEYCLOAK = new KeycloakContainer(image)
                .withNetwork(NETWORK)
                .withProviderClassesFrom("target/classes")
                .withRealmImportFiles("/realm-patients.json", "/realm-professionals.json")
                .withEnv("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
                .withEnv("KC_BOOTSTRAP_ADMIN_PASSWORD", "admin")
                .withEnv("KC_SPI_SMS_SENDER__PROVIDER", "simulator")
                .withEnv("KC_SPI_SMS_SENDER__SIMULATOR__ENABLED", "true")
                // Tous les tests partagent l'adresse de l'hôte : le plafond par adresse (REV-11-011) est relevé ici et éprouvé par SendCeilingsIT.
                .withEnv("KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__MAX_SENDS_PER_ADDRESS", "1000");
        KEYCLOAK.start();
    }

    private KeycloakFixture() {
    }

    /** Adresse de l'API web de Mailpit vue de l'hôte de test. */
    static String mailpitUrl() {
        return "http://" + MAILPIT.getHost() + ":" + MAILPIT.getMappedPort(8025);
    }

    static String baseUrl() {
        var url = KEYCLOAK.getAuthServerUrl();
        return url.endsWith("/") ? url.substring(0, url.length() - 1) : url;
    }
}
