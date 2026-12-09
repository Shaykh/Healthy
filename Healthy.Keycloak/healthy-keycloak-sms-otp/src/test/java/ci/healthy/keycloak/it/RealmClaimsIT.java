package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.util.List;
import java.util.UUID;
import org.junit.jupiter.api.Test;
import org.keycloak.representations.idm.CredentialRepresentation;
import org.keycloak.representations.idm.UserRepresentation;

/** Claims, audience, attributs en lecture seule et TOTP des deux realms importés : CT-11-009 et CT-11-015. */
class RealmClaimsIT {

    private static final ObjectMapper JSON = new ObjectMapper();
    private static final String E1 = "11111111-1111-4111-8111-111111111111";
    private static final String E2 = "22222222-2222-4222-8222-222222222222";
    private static final String PRO_REDIRECT = "http://localhost:4202/callback";

    private static JsonNode proClaims(String username, String password) throws Exception {
        var token = OidcBrowser.passwordGrantAccessToken("professionals", "healthy-e2e", username, password);
        return OidcBrowser.claims(token);
    }

    @Test
    void Given_ProfessionalInTwoEstablishments_When_TokenIssued_Then_CarriesEstablishmentsProfessionalIdAndAudience() throws Exception {
        var claims = proClaims("pro-multi", "pro-dev-password");

        assertThat(claims.get("aud").toString()).contains("healthy-api");
        assertThat(claims.get("professional_id").asText()).isEqualTo("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
        var establishments = claims.get("establishments");
        assertThat(establishments.isArray()).isTrue();
        assertThat(establishments).hasSize(2);
        assertThat(establishments.get(0).get("id").asText()).isEqualTo(E1);
        assertThat(establishments.get(0).get("roles").get(0).asText()).isEqualTo("practitioner");
        assertThat(establishments.get(1).get("id").asText()).isEqualTo(E2);
        assertThat(establishments.get(1).get("roles").get(0).asText()).isEqualTo("secretary");
        assertThat(claims.get("realm_access").get("roles").toString()).contains("professional", "doctor");
        // Le claim sub (portée basic de Keycloak 25) identifie le professionnel pour Staff : sans lui, ICurrentUser.Subject est vide.
        assertThat(claims.get("sub").asText()).isNotBlank();
    }

    @Test
    void Given_BackOfficeClient_When_PasswordGrantAttempted_Then_Refused() {
        org.assertj.core.api.Assertions.assertThatThrownBy(
                () -> OidcBrowser.passwordGrantAccessToken("professionals", "healthy-backoffice", "pro-multi", "pro-dev-password"))
                .hasMessageContaining("Password grant failed");
    }

    @Test
    void Given_PlatformAdministrator_When_TokenIssued_Then_PlatformRolesClaimContainsPlatformAdmin() throws Exception {
        var claims = proClaims("platform-admin", "pro-dev-password");

        // Le claim porte tous les rôles du realm (mapper standard) : le filtrage sur les rôles de plateforme est fait par les services.
        assertThat(claims.get("platform_roles").toString()).contains("platform_admin");
    }

    @Test
    void Given_PatientSignedInByOtp_When_TokenIssued_Then_CarriesPatientIdAndAudience() throws Exception {
        var phone = "+2250700000000";
        var browser = new OidcBrowser("patients", "healthy-patient-web", "http://localhost:4201/callback");
        browser.start();
        browser.submit(OidcBrowser.fields("phone", phone));
        var code = SmsCode.read(phone);
        var result = browser.submit(OidcBrowser.fields("code", code));

        var claims = OidcBrowser.claims(browser.exchangeCode(result).get("access_token").asText());

        assertThat(claims.get("patient_id").asText()).isEqualTo("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb");
        assertThat(claims.get("aud").toString()).contains("healthy-api");
        assertThat(claims.has("establishments")).isFalse();
        // Le claim sub (portée basic de Keycloak 25) doit aussi figurer dans le jeton patient.
        assertThat(claims.get("sub").asText()).isNotBlank();
    }

    @Test
    void Given_ProfessionalToken_When_UpdatingOwnClaimAttributesThroughAccountApi_Then_ValuesUnchanged() throws Exception {
        var token = OidcBrowser.passwordGrantAccessToken("professionals", "healthy-e2e", "pro-multi", "pro-dev-password");
        var body = "{\"firstName\":\"Multi\",\"lastName\":\"Etablissements\",\"email\":\"pro-multi@healthy.local\","
                + "\"attributes\":{\"professional_id\":[\"cccccccc-cccc-4ccc-8ccc-cccccccccccc\"],"
                + "\"establishments\":[\"[{\\\"id\\\":\\\"" + E1 + "\\\",\\\"roles\\\":[\\\"establishment_admin\\\"]}]\"]}}";
        var request = HttpRequest.newBuilder(URI.create(KeycloakFixture.baseUrl() + "/realms/professionals/account"))
                .header("Authorization", "Bearer " + token).header("Content-Type", "application/json")
                .POST(HttpRequest.BodyPublishers.ofString(body)).build();

        HttpResponse<String> response = HttpClient.newHttpClient().send(request, HttpResponse.BodyHandlers.ofString());

        // Selon la version, l'API refuse la modification ou l'ignore : dans les deux cas, la valeur ne change pas.
        assertThat(response.statusCode()).isIn(204, 400);
        var after = proClaims("pro-multi", "pro-dev-password");
        assertThat(after.get("professional_id").asText()).isEqualTo("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
        assertThat(after.get("establishments")).hasSize(2);
        assertThat(after.get("establishments").get(0).get("roles").get(0).asText()).isEqualTo("practitioner");
    }

    @Test
    void Given_PlatformAdministratorWithoutTotp_When_SigningIn_Then_TotpEnrolmentRequired() throws Exception {
        assertThat(signInWithPassword("platform-admin").body()).contains("kc-totp-settings-form");
    }

    @Test
    void Given_VerifierWithoutTotp_When_SigningIn_Then_TotpEnrolmentRequired() throws Exception {
        assertThat(signInWithPassword("platform-verifier").body()).contains("kc-totp-settings-form");
    }

    @Test
    void Given_EstablishmentAdministratorWithoutTotp_When_SigningIn_Then_TotpEnrolmentRequired() throws Exception {
        assertThat(signInWithPassword("pro-estab-admin").body()).contains("kc-totp-settings-form");
    }

    @Test
    void Given_OrdinaryProfessional_When_SigningIn_Then_NoTotpRequired() throws Exception {
        var page = signInWithPassword("pro-multi");

        assertThat(page.redirectsTo(PRO_REDIRECT)).isTrue();
    }

    @Test
    void Given_ProfessionalClient_When_OfflineAccessRequested_Then_NoOfflineToken() throws Exception {
        var response = OidcBrowser.passwordGrant("professionals", "healthy-e2e", "pro-multi", "pro-dev-password", "openid offline_access");

        if (response.statusCode() == 200) {
            // Un jeton de rafraîchissement hors ligne (typ Offline) survivrait à la session de 12 h : interdit (REV-11-004).
            var refresh = OidcBrowser.claims(JSON.readTree(response.body()).get("refresh_token").asText());
            assertThat(refresh.get("typ").asText()).isEqualTo("Refresh");
        } else {
            assertThat(response.statusCode()).isEqualTo(400);
            assertThat(JSON.readTree(response.body()).get("error").asText()).isEqualTo("invalid_scope");
        }
    }

    @Test
    void Given_RepeatedWrongPasswords_When_SigningIn_Then_TemporarilyLocked() throws Exception {
        // Le realm utilise l'e-mail comme nom d'utilisateur (inscription, itération 12) : le nom d'utilisateur est donc l'adresse.
        var username = "lock-" + UUID.randomUUID() + "@example.test";
        var user = new UserRepresentation();
        user.setUsername(username);
        user.setEmail(username);
        // verifyEmail est actif dans le realm : une adresse non vérifiée bloquerait la connexion par mot de passe.
        user.setEmailVerified(true);
        user.setFirstName("Lock");
        user.setLastName("Test");
        user.setEnabled(true);
        var credential = new CredentialRepresentation();
        credential.setType(CredentialRepresentation.PASSWORD);
        credential.setValue("pro-dev-password");
        credential.setTemporary(false);
        user.setCredentials(List.of(credential));
        try (var created = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals").users().create(user)) {
            assertThat(created.getStatus()).isEqualTo(201);
        }
        assertThat(OidcBrowser.passwordGrant("professionals", "healthy-e2e", username, "pro-dev-password", null).statusCode())
                .isEqualTo(200);

        for (int i = 0; i < 6; i++) {
            OidcBrowser.passwordGrant("professionals", "healthy-e2e", username, "wrong-password", null);
        }

        // Le bon mot de passe est lui aussi refusé pendant le verrouillage temporaire (REV-11-009).
        var locked = OidcBrowser.passwordGrant("professionals", "healthy-e2e", username, "pro-dev-password", null);
        assertThat(locked.statusCode()).isNotEqualTo(200);
        assertThat(JSON.readTree(locked.body()).get("error").asText()).isEqualTo("invalid_grant");
        // L'état de force brute du compte, côté administration, confirme un verrouillage temporaire (et non un simple refus).
        var realm = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals");
        var id = realm.users().searchByUsername(username, true).get(0).getId();
        assertThat(realm.attackDetection().bruteForceUserStatus(id).get("disabled")).isEqualTo(true);
    }

    private static OidcBrowser.Page signInWithPassword(String username) throws Exception {
        var browser = new OidcBrowser("professionals", "healthy-pro-web", PRO_REDIRECT);
        browser.start();
        return browser.submit(OidcBrowser.fields("username", username, "password", "pro-dev-password", "credentialId", ""));
    }
}
