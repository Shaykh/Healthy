package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import com.fasterxml.jackson.databind.JsonNode;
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
 * Client confidentiel {@code healthy-staff-admin} du realm {@code professionals} (itération 12, D7) : il écrit les attributs
 * {@code professional_id} et {@code establishments} et le rôle {@code mfa_required}, et rien d'autre (aucune administration de realm).
 */
class StaffAdminClientIT {

    private static final ObjectMapper JSON = new ObjectMapper();
    private static final HttpClient HTTP = HttpClient.newHttpClient();
    // Secret de développement du realm exporté (jamais utilisé hors développement).
    private static final String SECRET = "healthy-staff-admin-dev-secret";

    private static String serviceToken() throws Exception {
        var form = "grant_type=client_credentials&client_id=healthy-staff-admin&client_secret=" + URLEncoder.encode(SECRET, StandardCharsets.UTF_8);
        var request = HttpRequest.newBuilder(URI.create(OidcBrowser.tokenEndpoint("professionals")))
                .header("Content-Type", "application/x-www-form-urlencoded").POST(HttpRequest.BodyPublishers.ofString(form)).build();
        var response = HTTP.send(request, HttpResponse.BodyHandlers.ofString());
        assertThat(response.statusCode()).as(response.body()).isEqualTo(200);
        return JSON.readTree(response.body()).get("access_token").asText();
    }

    private static HttpResponse<String> admin(String method, String path, String token, String body) throws Exception {
        var builder = HttpRequest.newBuilder(URI.create(KeycloakFixture.baseUrl() + "/admin/realms" + path))
                .header("Authorization", "Bearer " + token).header("Content-Type", "application/json");
        builder.method(method, body == null ? HttpRequest.BodyPublishers.noBody() : HttpRequest.BodyPublishers.ofString(body));
        return HTTP.send(builder.build(), HttpResponse.BodyHandlers.ofString());
    }

    private static UserRepresentation createProfessional() {
        var username = "sync-" + UUID.randomUUID() + "@example.test";
        var user = new UserRepresentation();
        user.setUsername(username);
        user.setEmail(username);
        user.setFirstName("Sync");
        user.setLastName("Test");
        user.setEnabled(true);
        var realm = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals");
        try (var created = realm.users().create(user)) {
            assertThat(created.getStatus()).isEqualTo(201);
        }
        return realm.users().searchByUsername(username, true).get(0);
    }

    @Test
    void Given_StaffAdminClient_When_RequestingToken_Then_RolesAreLimitedToUserManagement() throws Exception {
        var claims = OidcBrowser.claims(serviceToken());

        var roles = new HashSet<String>();
        claims.path("resource_access").path("realm-management").path("roles").forEach(r -> roles.add(r.asText()));
        // query-users et query-groups sont les rôles composites de view-users : aucun rôle d'administration de realm.
        assertThat(roles).containsOnly("view-users", "manage-users", "query-users", "query-groups");
        assertThat(claims.path("realm_access").path("roles").toString()).doesNotContain("platform_admin", "verifier", "support");
    }

    @Test
    void Given_StaffAdminClient_When_UpdatingProfessionalAttributes_Then_ClaimAttributesAreStored() throws Exception {
        var user = createProfessional();
        var professionalId = UUID.randomUUID().toString();
        var establishments = "[{\"id\":\"" + UUID.randomUUID() + "\",\"roles\":[\"establishment_admin\"]}]";
        var body = JSON.createObjectNode();
        body.put("username", user.getUsername()).put("email", user.getEmail()).put("firstName", "Sync").put("lastName", "Test").put("enabled", true);
        var attributes = body.putObject("attributes");
        attributes.putArray("professional_id").add(professionalId);
        attributes.putArray("establishments").add(establishments);

        var response = admin("PUT", "/professionals/users/" + user.getId(), serviceToken(), JSON.writeValueAsString(body));

        assertThat(response.statusCode()).as(response.body()).isEqualTo(204);
        var stored = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals").users().get(user.getId()).toRepresentation();
        assertThat(stored.getAttributes().get("professional_id")).containsExactly(professionalId);
        assertThat(stored.getAttributes().get("establishments")).containsExactly(establishments);
    }

    @Test
    void Given_StaffAdminClient_When_MappingMfaRequiredRole_Then_RoleIsGranted() throws Exception {
        var user = createProfessional();
        var token = serviceToken();
        // Lire un rôle par son nom exige view-realm, que le client n'a pas : le rôle est lu parmi ceux que l'utilisateur peut recevoir.
        var available = admin("GET", "/professionals/users/" + user.getId() + "/role-mappings/realm/available", token, null);
        assertThat(available.statusCode()).as(available.body()).isEqualTo(200);
        JsonNode roleNode = null;
        for (var candidate : JSON.readTree(available.body())) {
            if ("mfa_required".equals(candidate.get("name").asText())) {
                roleNode = candidate;
            }
        }
        assertThat(roleNode).as("mfa_required is assignable").isNotNull();

        var mapped = admin("POST", "/professionals/users/" + user.getId() + "/role-mappings/realm", token, "[" + JSON.writeValueAsString(roleNode) + "]");

        assertThat(mapped.statusCode()).as(mapped.body()).isEqualTo(204);
        var roles = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals").users().get(user.getId()).roles().realmLevel().listAll();
        assertThat(roles).extracting(r -> r.getName()).contains(roleNode.get("name").asText());
    }

    @Test
    void Given_StaffAdminClient_When_CreatingARealmOrChangingRealmSettings_Then_Forbidden() throws Exception {
        var token = serviceToken();

        var created = admin("POST", "", token, "{\"realm\":\"intruder-" + UUID.randomUUID() + "\",\"enabled\":true}");
        var changed = admin("PUT", "/professionals", token, "{\"realm\":\"professionals\",\"registrationAllowed\":false}");

        assertThat(created.statusCode()).isIn(401, 403);
        assertThat(changed.statusCode()).isEqualTo(403);
    }
}
