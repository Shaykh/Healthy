package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import com.fasterxml.jackson.databind.ObjectMapper;
import java.net.URI;
import java.net.URLEncoder;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.charset.StandardCharsets;
import java.util.HashSet;
import java.util.UUID;
import org.junit.jupiter.api.Test;
import org.keycloak.representations.idm.UserRepresentation;

/**
 * Client confidentiel {@code healthy-patient-admin} du realm {@code patients} (itération 13, D6) : il écrit l'attribut
 * {@code patient_id}, change le nom d'utilisateur et le téléphone, ferme les sessions et supprime un compte, et ne peut rien
 * sur le realm {@code professionals} ni sur la configuration du realm.
 */
class PatientAdminClientIT {

    private static final ObjectMapper JSON = new ObjectMapper();
    private static final HttpClient HTTP = HttpClient.newHttpClient();
    // Secret de développement du realm exporté (jamais utilisé hors développement).
    private static final String SECRET = "healthy-patient-admin-dev-secret";

    private static HttpResponse<String> tokenResponse(String realm) throws Exception {
        var form = "grant_type=client_credentials&client_id=healthy-patient-admin&client_secret=" + URLEncoder.encode(SECRET, StandardCharsets.UTF_8);
        var request = HttpRequest.newBuilder(URI.create(OidcBrowser.tokenEndpoint(realm)))
                .header("Content-Type", "application/x-www-form-urlencoded").POST(HttpRequest.BodyPublishers.ofString(form)).build();
        return HTTP.send(request, HttpResponse.BodyHandlers.ofString());
    }

    private static String serviceToken() throws Exception {
        var response = tokenResponse("patients");
        assertThat(response.statusCode()).as(response.body()).isEqualTo(200);
        return JSON.readTree(response.body()).get("access_token").asText();
    }

    private static HttpResponse<String> admin(String method, String path, String token, String body) throws Exception {
        var builder = HttpRequest.newBuilder(URI.create(KeycloakFixture.baseUrl() + "/admin/realms" + path))
                .header("Authorization", "Bearer " + token).header("Content-Type", "application/json");
        builder.method(method, body == null ? HttpRequest.BodyPublishers.noBody() : HttpRequest.BodyPublishers.ofString(body));
        return HTTP.send(builder.build(), HttpResponse.BodyHandlers.ofString());
    }

    private static UserRepresentation createPatient() {
        var phone = "+22507" + String.format("%08d", Math.abs(UUID.randomUUID().getMostSignificantBits()) % 100_000_000L);
        var user = new UserRepresentation();
        user.setUsername(phone);
        user.setEnabled(true);
        var realm = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("patients");
        try (var created = realm.users().create(user)) {
            assertThat(created.getStatus()).isEqualTo(201);
        }
        return realm.users().searchByUsername(phone, true).get(0);
    }

    @Test
    void Given_PatientAdminClient_When_RequestingToken_Then_RolesAreLimitedToUserManagement() throws Exception {
        var claims = OidcBrowser.claims(serviceToken());

        var roles = new HashSet<String>();
        claims.path("resource_access").path("realm-management").path("roles").forEach(r -> roles.add(r.asText()));
        assertThat(roles).containsOnly("view-users", "manage-users", "query-users", "query-groups");
        assertThat(claims.path("realm_access").path("roles").toString()).doesNotContain("patient\"");
    }

    @Test
    void Given_PatientAdminClient_When_UpdatingAttributesAndUsername_Then_Stored() throws Exception {
        var user = createPatient();
        var patientId = UUID.randomUUID().toString();
        var newPhone = "+22507" + String.format("%08d", Math.abs(UUID.randomUUID().getLeastSignificantBits()) % 100_000_000L);
        var body = JSON.createObjectNode();
        body.put("username", newPhone).put("enabled", true);
        var attributes = body.putObject("attributes");
        attributes.putArray("patient_id").add(patientId);
        attributes.putArray("phone_number").add(newPhone);

        var response = admin("PUT", "/patients/users/" + user.getId(), serviceToken(), JSON.writeValueAsString(body));

        assertThat(response.statusCode()).as(response.body()).isEqualTo(204);
        var stored = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("patients").users().get(user.getId()).toRepresentation();
        assertThat(stored.getUsername()).isEqualTo(newPhone);
        assertThat(stored.getAttributes().get("patient_id")).containsExactly(patientId);
        assertThat(stored.getAttributes().get("phone_number")).containsExactly(newPhone);
    }

    @Test
    void Given_PatientAdminClient_When_LoggingOutAndDeletingUser_Then_SessionsClosedAndUserRemoved() throws Exception {
        var user = createPatient();
        var token = serviceToken();

        var logout = admin("POST", "/patients/users/" + user.getId() + "/logout", token, null);
        var deleted = admin("DELETE", "/patients/users/" + user.getId(), token, null);

        assertThat(logout.statusCode()).as(logout.body()).isEqualTo(204);
        assertThat(deleted.statusCode()).as(deleted.body()).isEqualTo(204);
        var lookup = admin("GET", "/patients/users/" + user.getId(), token, null);
        assertThat(lookup.statusCode()).isEqualTo(404);
    }

    @Test
    void Given_PatientAdminClient_When_TouchingProfessionalsRealm_Then_NoAccess() throws Exception {
        // Un jeton du realm patients n'est pas accepté par l'API d'administration du realm professionals : le client n'y existe pas.
        var professionalsToken = tokenResponse("professionals");
        assertThat(professionalsToken.statusCode()).isIn(400, 401);

        var token = serviceToken();
        var users = admin("GET", "/professionals/users", token, null);
        var created = admin("POST", "/professionals/users", token, "{\"username\":\"intruder@example.test\",\"enabled\":true}");

        assertThat(users.statusCode()).isIn(401, 403);
        assertThat(created.statusCode()).isIn(401, 403);
    }

    @Test
    void Given_PatientAdminClient_When_ChangingRealmSettings_Then_Forbidden() throws Exception {
        var token = serviceToken();

        var created = admin("POST", "", token, "{\"realm\":\"intruder-" + UUID.randomUUID() + "\",\"enabled\":true}");
        var changed = admin("PUT", "/patients", token, "{\"realm\":\"patients\",\"registrationAllowed\":true}");

        assertThat(created.statusCode()).isIn(401, 403);
        assertThat(changed.statusCode()).isEqualTo(403);
    }
}
