package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import com.fasterxml.jackson.databind.node.ObjectNode;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.util.List;
import java.util.Map;
import org.junit.jupiter.api.Test;

/**
 * Marqueur {@code mfa_logout_pending} posé par Staff (itération 16) : la personne ne peut ni le voir, ni le poser, ni le retirer par
 * l'API de compte, et il ne figure dans aucun jeton.
 */
class StaffLogoutMarkerIT {

    private static final ObjectMapper JSON = new ObjectMapper();
    private static final String MARKER = "mfa_logout_pending";

    private static org.keycloak.admin.client.resource.UserResource user(String username) {
        return KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals").users().get(MfaTestSupport.userId(username));
    }

    private static void setByAdministration(String username) {
        var representation = user(username).toRepresentation();
        representation.singleAttribute(MARKER, "true");
        user(username).update(representation);
    }

    private static List<String> markerSeenByAdministration(String username) {
        Map<String, List<String>> attributes = user(username).toRepresentation().getAttributes();
        return attributes == null ? null : attributes.get(MARKER);
    }

    /** Jeton de la console de compte, seule porte d'écriture de la personne sur son profil. */
    private static String accountToken(String username) throws Exception {
        var browser = new OidcBrowser("professionals", "account-console", KeycloakFixture.baseUrl() + "/realms/professionals/account/");
        var signedIn = MfaTestSupport.password(browser, username);
        return browser.exchangeCode(signedIn).get("access_token").asText();
    }

    private static HttpResponse<String> account(String token, String method, String body) throws Exception {
        var request = HttpRequest.newBuilder(URI.create(KeycloakFixture.baseUrl() + "/realms/professionals/account/?userProfileMetadata=true"))
                .header("Authorization", "Bearer " + token).header("Accept", "application/json").header("Content-Type", "application/json")
                .method(method, body == null ? HttpRequest.BodyPublishers.noBody() : HttpRequest.BodyPublishers.ofString(body)).build();
        return HttpClient.newHttpClient().send(request, HttpResponse.BodyHandlers.ofString());
    }

    @Test
    void Given_TheAccountApi_When_TheOwnerTriesToWriteTheMarker_Then_ItIsNeitherShownNorStored() throws Exception {
        var username = MfaTestSupport.createUser(false);
        var token = accountToken(username);
        var profile = (ObjectNode) JSON.readTree(account(token, "GET", null).body());
        profile.withObject("/attributes").putArray(MARKER).add("true");

        var written = account(token, "POST", profile.toString());

        assertThat(written.statusCode()).isIn(204, 400, 403);
        assertThat(markerSeenByAdministration(username)).isNull();
    }

    @Test
    void Given_AMarkerSetByTheAdministration_When_TheOwnerRewritesTheProfileWithoutIt_Then_ItStays() throws Exception {
        var username = MfaTestSupport.createUser(false);
        var token = accountToken(username);
        setByAdministration(username);
        var response = account(token, "GET", null);
        assertThat(response.body()).doesNotContain(MARKER);
        var profile = (ObjectNode) JSON.readTree(response.body());

        account(token, "POST", profile.toString());

        assertThat(markerSeenByAdministration(username)).containsExactly("true");
    }

    @Test
    void Given_AMarkedAccount_When_SigningIn_Then_NoTokenCarriesTheMarker() throws Exception {
        var username = MfaTestSupport.createUser(false);
        setByAdministration(username);
        var browser = MfaTestSupport.proBrowser();

        var tokens = browser.exchangeCode(MfaTestSupport.password(browser, username));

        for (var name : new String[] {"access_token", "id_token"}) {
            JsonNode claims = OidcBrowser.claims(tokens.get(name).asText());
            assertThat(claims.toString()).as(name).doesNotContain(MARKER);
        }
    }
}
