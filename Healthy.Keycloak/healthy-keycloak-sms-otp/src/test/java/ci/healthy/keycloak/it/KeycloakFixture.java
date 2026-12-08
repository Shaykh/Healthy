package ci.healthy.keycloak.it;

import dasniko.testcontainers.keycloak.KeycloakContainer;
import java.util.Set;
import java.util.concurrent.ConcurrentHashMap;

/**
 * Conteneur Keycloak partagé par les tests d'intégration : image épinglée (propriété {@code keycloak.image} de la POM),
 * fournisseur chargé depuis {@code target/classes}, realms du dépôt importés, simulateur SMS activé explicitement.
 */
final class KeycloakFixture {

    static final KeycloakContainer KEYCLOAK;

    /** Codes lus par les tests : ils ne doivent apparaître dans aucun journal du conteneur. */
    static final Set<String> CODES_SEEN = ConcurrentHashMap.newKeySet();
    /** Numéros utilisés par les tests : ils ne doivent apparaître en clair dans aucun journal. */
    static final Set<String> PHONES_USED = ConcurrentHashMap.newKeySet();

    static {
        var image = System.getProperty("keycloak.image", "quay.io/keycloak/keycloak:25.0");
        KEYCLOAK = new KeycloakContainer(image)
                .withProviderClassesFrom("target/classes")
                .withRealmImportFiles("/realm-patients.json", "/realm-professionals.json")
                .withEnv("KEYCLOAK_ADMIN", "admin")
                .withEnv("KEYCLOAK_ADMIN_PASSWORD", "admin")
                .withEnv("KC_SPI_SMS_SENDER_PROVIDER", "simulator")
                .withEnv("KC_SPI_SMS_SENDER_SIMULATOR_ENABLED", "true");
        KEYCLOAK.start();
    }

    private KeycloakFixture() {
    }

    static String baseUrl() {
        var url = KEYCLOAK.getAuthServerUrl();
        return url.endsWith("/") ? url.substring(0, url.length() - 1) : url;
    }
}
