package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import org.junit.jupiter.api.Test;
import org.keycloak.representations.idm.AdminEventRepresentation;

/**
 * Trace automatique du retrait d'un second facteur par le support (itération 16, complément du 24/12/2026) : le realm importé persiste
 * les événements d'administration, sans le contenu modifié. Rien n'est activé par le test.
 */
class SupportRemovalAuditIT {

    @Test
    void Given_TheImportedRealm_When_AnAdministratorRemovesFactorsAndClosesSessions_Then_EachActionLeavesATraceWithoutContent()
            throws Exception {
        var keycloak = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient();
        var realm = keycloak.realm("professionals");
        var administrator = keycloak.realm("master").users()
                .searchByUsername(KeycloakFixture.KEYCLOAK.getAdminUsername(), true).get(0).getId();

        var username = MfaTestSupport.createUser(true);
        var browser = MfaTestSupport.proBrowser();
        var page = MfaTestSupport.password(browser, username);
        var next = MfaTestSupport.enrolTotp(browser, page, MfaTestSupport.totpSecret(page));
        browser.submit(new SoftwareAuthenticator().register(next.body(), KeycloakFixture.baseUrl()));
        var id = MfaTestSupport.userId(username);
        var credentials = realm.users().get(id).credentials();
        var totp = credentials.stream().filter(c -> c.getType().equals("otp")).findFirst().orElseThrow().getId();
        var passkey = credentials.stream().filter(c -> c.getType().equals("webauthn-passwordless")).findFirst().orElseThrow().getId();
        var before = System.currentTimeMillis() - 1000;

        realm.users().get(id).removeCredential(totp);
        realm.users().get(id).removeCredential(passkey);
        realm.users().get(id).logout();

        var events = realm.getAdminEvents().stream().filter(e -> e.getResourcePath().startsWith("users/" + id)).toList();
        for (var path : new String[] {"/credentials/" + totp, "/credentials/" + passkey, "/logout"}) {
            assertThat(events).filteredOn(e -> e.getResourcePath().equals("users/" + id + path)).as(path).singleElement()
                    .satisfies(e -> assertTrace(e, administrator, before));
        }
        assertThat(events).allSatisfy(e -> assertThat(e.getRepresentation()).as("no content").isNull());
    }

    private static void assertTrace(AdminEventRepresentation event, String administrator, long notBefore) {
        assertThat(event.getAuthDetails().getUserId()).as("author").isEqualTo(administrator);
        assertThat(event.getAuthDetails().getIpAddress()).as("IP address").isNotBlank();
        assertThat(event.getTime()).as("date").isGreaterThanOrEqualTo(notBefore);
        assertThat(event.getRepresentation()).as("no content").isNull();
    }
}
