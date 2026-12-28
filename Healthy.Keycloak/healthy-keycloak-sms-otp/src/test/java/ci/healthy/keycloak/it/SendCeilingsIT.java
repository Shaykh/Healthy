package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import dasniko.testcontainers.keycloak.KeycloakContainer;
import java.io.IOException;
import org.junit.jupiter.api.Test;

/**
 * Plafonds d'envoi de SMS (REV-11-011, CT-13-024) contre un Keycloak réel démarré avec des plafonds bas : par adresse IP du
 * client et global horaire ; l'en-tête {@code X-Forwarded-For} n'est cru que d'un proxy de confiance. Le refus affiche le
 * message de RG-002 existant.
 */
class SendCeilingsIT {

    private static final String REDIRECT = "http://localhost:4201/callback";
    private static final String REFUSED = "Trop de codes";
    private static final String TRUSTED_DOCKER_NETWORKS = "172.16.0.0/12, 10.0.0.0/8, 192.168.0.0/16";

    private static KeycloakContainer container(int perAddress, int global, String trustedProxies) {
        var image = System.getProperty("keycloak.image", "quay.io/keycloak/keycloak:26.8.4");
        var keycloak = new KeycloakContainer(image)
                .withProviderClassesFrom("target/classes")
                .withRealmImportFiles("/realm-patients.json")
                .withEnv("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
                .withEnv("KC_BOOTSTRAP_ADMIN_PASSWORD", "admin")
                .withEnv("KC_SPI_SMS_SENDER__PROVIDER", "simulator")
                .withEnv("KC_SPI_SMS_SENDER__SIMULATOR__ENABLED", "true")
                .withEnv("KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__MAX_SENDS_PER_ADDRESS", Integer.toString(perAddress))
                .withEnv("KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__MAX_SENDS_GLOBAL", Integer.toString(global));
        if (trustedProxies != null) {
            keycloak.withEnv("KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__TRUSTED_PROXIES", trustedProxies);
        }
        return keycloak;
    }

    private static String baseUrl(KeycloakContainer keycloak) {
        var url = keycloak.getAuthServerUrl();
        return url.endsWith("/") ? url.substring(0, url.length() - 1) : url;
    }

    /** Demande un code pour {@code phone} depuis un navigateur neuf (envoyant éventuellement un en-tête forgé) et renvoie la page reçue. */
    private static String requestCode(String base, String phone, String forwardedFor) throws IOException, InterruptedException {
        var browser = new OidcBrowser(base, "patients", "healthy-patient-web", REDIRECT);
        if (forwardedFor != null) {
            browser.withHeader("X-Forwarded-For", forwardedFor);
        }
        browser.start();
        return browser.submit(OidcBrowser.fields("phone", phone)).body();
    }

    @Test
    void Given_PerAddressCeiling_When_OneAddressRequestsManyNumbers_Then_RefusedAndForgedHeaderIgnored() throws Exception {
        try (var keycloak = container(3, 1000, null)) {
            keycloak.start();
            var base = baseUrl(keycloak);

            // Sans proxy de confiance, l'en-tête forgé ne change pas l'adresse comptée : trois envois acceptés, le quatrième refusé.
            for (int i = 1; i <= 3; i++) {
                assertThat(requestCode(base, "+225070000020" + i, "198.51.100." + i)).contains("kc-sms-code-form");
            }
            var refused = requestCode(base, "+2250700000204", "198.51.100.99");

            assertThat(refused).contains("kc-sms-phone-form").contains(REFUSED).contains("UTC");
        }
    }

    @Test
    void Given_TrustedProxy_When_ForwardedAddressesDiffer_Then_CeilingAppliesPerClientAddress() throws Exception {
        // Le pair de test est la passerelle du réseau Docker (plages privées) : un proxy de confiance ; les adresses transmises (documentation, 198.51.100.0/24) restent hors de la liste.
        try (var keycloak = container(1, 1000, TRUSTED_DOCKER_NETWORKS)) {
            keycloak.start();
            var base = baseUrl(keycloak);

            assertThat(requestCode(base, "+2250700000301", "198.51.100.1")).contains("kc-sms-code-form");
            assertThat(requestCode(base, "+2250700000302", "198.51.100.2")).contains("kc-sms-code-form");
            var refused = requestCode(base, "+2250700000303", "198.51.100.1");

            assertThat(refused).contains("kc-sms-phone-form").contains(REFUSED);
        }
    }

    @Test
    void Given_PerNumberCeiling_When_OneNumberExceedsIt_Then_OnlyThatNumberIsRefused() throws Exception {
        try (var keycloak = container(1000, 1000, null)) {
            keycloak.withEnv("KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__MAX_SENDS_PER_NUMBER", "2").start();
            var base = baseUrl(keycloak);

            assertThat(requestCode(base, "+2250700000501", null)).contains("kc-sms-code-form");
            assertThat(requestCode(base, "+2250700000501", null)).contains("kc-sms-code-form");
            assertThat(requestCode(base, "+2250700000501", null)).contains("kc-sms-phone-form").contains(REFUSED);
            assertThat(requestCode(base, "+2250700000502", null)).contains("kc-sms-code-form");
        }
    }

    @Test
    void Given_GlobalHourlyCeiling_When_ReachedByDifferentAddresses_Then_EveryoneRefused() throws Exception {
        try (var keycloak = container(1000, 2, TRUSTED_DOCKER_NETWORKS)) {
            keycloak.start();
            var base = baseUrl(keycloak);

            assertThat(requestCode(base, "+2250700000401", "198.51.100.1")).contains("kc-sms-code-form");
            assertThat(requestCode(base, "+2250700000402", "198.51.100.2")).contains("kc-sms-code-form");
            var refused = requestCode(base, "+2250700000403", "198.51.100.3");

            assertThat(refused).contains("kc-sms-phone-form").contains(REFUSED);
        }
    }
}
