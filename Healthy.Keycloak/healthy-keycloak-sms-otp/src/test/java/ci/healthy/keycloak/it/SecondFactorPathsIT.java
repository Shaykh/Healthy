package ci.healthy.keycloak.it;

import static ci.healthy.keycloak.it.MfaTestSupport.PASSWORD;
import static org.assertj.core.api.Assertions.assertThat;

import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.util.List;
import org.junit.jupiter.api.Test;

/**
 * Autres chemins qui pourraient éviter le second facteur d'un compte {@code mfa_required} (itération 16, D16) : liens d'action
 * envoyés par e-mail, connexion directe par mot de passe, rôle attribué pendant une session ouverte.
 */
class SecondFactorPathsIT {

    /** Compte {@code mfa_required} dont le TOTP est enrôlé. */
    private static String enrolledAccount() throws Exception {
        var username = MfaTestSupport.createUser(true);
        var browser = MfaTestSupport.proBrowser();
        var page = MfaTestSupport.password(browser, username);
        MfaTestSupport.enrolTotp(browser, page, MfaTestSupport.totpSecret(page));
        return username;
    }

    private static org.keycloak.admin.client.resource.UserResource user(String username) {
        return KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals").users().get(MfaTestSupport.userId(username));
    }

    @Test
    void Given_AnAdministratorActionEmail_When_TheLinkIsFollowed_Then_NoSessionIsOpenedWithoutTheTotp() throws Exception {
        var username = enrolledAccount();
        user(username).executeActionsEmail("healthy-pro-web", MfaTestSupport.PRO_REDIRECT, List.of("UPDATE_PASSWORD"));
        var browser = MfaTestSupport.proBrowser();

        var page = browser.open(MfaTestSupport.awaitLinkSentTo(username));
        // Page « cliquez pour continuer » puis actions demandées : on va jusqu'au bout du parcours proposé.
        var proceed = java.util.regex.Pattern.compile("href=\"([^\"]*login-actions/action-token[^\"]*)\"").matcher(page.body());
        if (proceed.find()) {
            page = browser.open(proceed.group(1));
        }
        if (page.body().contains("password-new")) {
            page = browser.submit(OidcBrowser.fields("password-new", "Another-Dev-Pass-9!", "password-confirm", "Another-Dev-Pass-9!"));
        }

        // Aucune session : la demande suivante de connexion montre le formulaire, pas une redirection vers l'application.
        var next = browser.start();
        assertThat(next.location()).as("SSO session after an action link").isNull();
    }

    @Test
    void Given_ThePublicAdminCliClient_When_AnUnenrolledAccountUsesAPasswordGrant_Then_TheTokenIsNotAcceptedByThePlatform() throws Exception {
        var username = MfaTestSupport.createUser(true);

        var response = OidcBrowser.passwordGrant("professionals", "admin-cli", username, PASSWORD, null);

        if (response.statusCode() == 200) {
            var token = new com.fasterxml.jackson.databind.ObjectMapper().readTree(response.body()).get("access_token").asText();
            var claims = OidcBrowser.claims(token);
            assertThat(String.valueOf(claims.get("aud"))).doesNotContain("healthy-api").doesNotContain("account");
        }
    }

    @Test
    void Given_AnEnrolledAccount_When_APasswordGrantOmitsTheTotp_Then_Refused() throws Exception {
        var username = enrolledAccount();

        assertThat(OidcBrowser.passwordGrant("professionals", "admin-cli", username, PASSWORD, null).statusCode()).isNotEqualTo(200);
    }

    /**
     * Le flux ne redemande rien à une session existante : la garantie vient de Staff, qui ferme les sessions au moment où il impose le
     * second facteur (test de Staff). Ici : avec le client {@code healthy-staff-admin} et ses seuls droits, la fermeture suffit à ce que la
     * connexion suivante exige le TOTP et que le jeton de rafraîchissement ne serve plus.
     */
    @Test
    void Given_ASessionOpenedByPasswordAlone_When_TheRoleIsAssignedAndStaffClosesTheSessions_Then_TheTotpIsRequiredAgain() throws Exception {
        var username = MfaTestSupport.createUser(false);
        var browser = MfaTestSupport.proBrowser();
        var signedIn = MfaTestSupport.password(browser, username);
        var refreshToken = browser.exchangeCode(signedIn).get("refresh_token").asText();
        var realm = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals");
        user(username).roles().realmLevel().add(List.of(realm.roles().get("mfa_required").toRepresentation()));

        var closed = post(KeycloakFixture.baseUrl() + "/admin/realms/professionals/users/" + MfaTestSupport.userId(username) + "/logout",
                "Bearer " + staffAdminToken(), "");
        assertThat(closed.statusCode()).isEqualTo(204);

        var refreshed = post(OidcBrowser.tokenEndpoint("professionals"), null,
                "grant_type=refresh_token&client_id=healthy-pro-web&refresh_token=" + refreshToken);
        assertThat(refreshed.statusCode()).isEqualTo(400);
        assertThat(browser.start().location()).as("no SSO redirect").isNull();
        var again = browser.submit(OidcBrowser.fields("username", username, "password", PASSWORD, "credentialId", ""));
        assertThat(again.location()).isNull();
        assertThat(again.body()).contains("kc-totp-settings-form");
    }

    private static String staffAdminToken() throws Exception {
        var response = post(OidcBrowser.tokenEndpoint("professionals"), null,
                "grant_type=client_credentials&client_id=healthy-staff-admin&client_secret=healthy-staff-admin-dev-secret");
        return new com.fasterxml.jackson.databind.ObjectMapper().readTree(response.body()).get("access_token").asText();
    }

    private static HttpResponse<String> post(String url, String authorization, String form) throws Exception {
        var request = HttpRequest.newBuilder(URI.create(url)).header("Content-Type", "application/x-www-form-urlencoded")
                .POST(HttpRequest.BodyPublishers.ofString(form));
        if (authorization != null) {
            request.header("Authorization", authorization);
        }
        return HttpClient.newHttpClient().send(request.build(), HttpResponse.BodyHandlers.ofString());
    }
}
