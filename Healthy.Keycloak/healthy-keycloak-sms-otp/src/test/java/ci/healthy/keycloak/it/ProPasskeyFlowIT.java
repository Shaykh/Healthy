package ci.healthy.keycloak.it;

import static ci.healthy.keycloak.it.MfaTestSupport.PASSWORD;
import static ci.healthy.keycloak.it.MfaTestSupport.PRO_REDIRECT;
import static org.assertj.core.api.Assertions.assertThat;

import org.junit.jupiter.api.Test;

/**
 * Flux {@code pro-browser} avec clés d'accès (itération 16, D16 ; CT-16-030) : enrôlement proposé après mot de passe et TOTP,
 * connexion par clé d'accès sans TOTP, et surtout aucun chemin qui laisse entrer un compte {@code mfa_required} avec le seul mot de passe.
 */
class ProPasskeyFlowIT {

    /** Compte enrôlé : navigateur ayant fini l'enrôlement TOTP, arrêté sur la page qui suit, et son secret. */
    private record Enrolled(String username, OidcBrowser browser, OidcBrowser.Page next, String totpSecret) {
    }

    private static Enrolled enrolTotp() throws Exception {
        var username = MfaTestSupport.createUser(true);
        var browser = MfaTestSupport.proBrowser();
        var page = MfaTestSupport.password(browser, username);
        var secret = MfaTestSupport.totpSecret(page);
        return new Enrolled(username, browser, MfaTestSupport.enrolTotp(browser, page, secret), secret);
    }

    /** Ouvre la page de connexion, envoie une assertion de clé d'accès. */
    private static OidcBrowser.Page passkeySignIn(OidcBrowser browser, SoftwareAuthenticator key, boolean userVerified) throws Exception {
        var login = browser.start();
        return browser.submit(key.authenticate(login.body(), KeycloakFixture.baseUrl(), userVerified));
    }

    @Test
    void Given_PasswordAndTotpCompleted_When_TheSignInEnds_Then_APasskeyIsProposedAndCanBeDeclined() throws Exception {
        var account = enrolTotp();

        assertThat(account.next().body()).contains("cancelWebAuthnAIA").contains("registerByWebAuthn");
        var declined = account.browser().submit(OidcBrowser.fields("cancel-aia", "true"));

        assertThat(declined.redirectsTo(PRO_REDIRECT)).isTrue();
        assertThat(MfaTestSupport.credentialTypes(account.username())).doesNotContain("webauthn-passwordless");
    }

    @Test
    void Given_APasskeyDeclined_When_SigningInAgainOnTheSameBrowser_Then_ItIsNotProposedAgain() throws Exception {
        var account = enrolTotp();
        var browser = account.browser();
        browser.submit(OidcBrowser.fields("cancel-aia", "true"));

        browser.signOut();
        MfaTestSupport.password(browser, account.username());
        var result = browser.submit(OidcBrowser.fields("otp", MfaTestSupport.nextTotp(account.totpSecret())));

        assertThat(result.redirectsTo(PRO_REDIRECT)).isTrue();
    }

    @Test
    void Given_AnAccountWithoutTotp_When_SigningInByPasswordOnly_Then_NoPasskeyIsProposed() throws Exception {
        var username = MfaTestSupport.createUser(false);

        var result = MfaTestSupport.password(MfaTestSupport.proBrowser(), username);

        assertThat(result.redirectsTo(PRO_REDIRECT)).isTrue();
    }

    @Test
    void Given_AnEnrolledPasskey_When_SigningInWithIt_Then_NoPasswordNorTotpIsAsked() throws Exception {
        var account = enrolTotp();
        var key = new SoftwareAuthenticator();
        var registered = account.browser().submit(key.register(account.next().body(), KeycloakFixture.baseUrl()));
        assertThat(registered.redirectsTo(PRO_REDIRECT)).as(registered.body()).isTrue();
        assertThat(MfaTestSupport.credentialTypes(account.username())).contains("webauthn-passwordless");

        var browser = MfaTestSupport.proBrowser();
        var result = passkeySignIn(browser, key, true);

        assertThat(result.redirectsTo(PRO_REDIRECT)).as(result.body()).isTrue();
        var claims = OidcBrowser.claims(browser.exchangeCode(result).get("access_token").asText());
        assertThat(claims.get("preferred_username").asText()).isEqualTo(account.username());
        assertThat(claims.get("realm_access").get("roles").toString()).contains("mfa_required");
    }

    @Test
    void Given_APasskeyWithoutUserVerification_When_SigningIn_Then_Refused() throws Exception {
        var account = enrolTotp();
        var key = new SoftwareAuthenticator();
        account.browser().submit(key.register(account.next().body(), KeycloakFixture.baseUrl()));

        var result = passkeySignIn(MfaTestSupport.proBrowser(), key, false);

        assertThat(result.location()).isNull();
    }

    @Test
    void Given_AnMfaRequiredAccountWithAPasskeyAndTotp_When_SigningInByPassword_Then_TheTotpIsStillRequired() throws Exception {
        var account = enrolTotp();
        var key = new SoftwareAuthenticator();
        account.browser().submit(key.register(account.next().body(), KeycloakFixture.baseUrl()));
        assertThat(MfaTestSupport.credentialTypes(account.username())).contains("otp", "webauthn-passwordless");

        var browser = MfaTestSupport.proBrowser();
        var afterPassword = MfaTestSupport.password(browser, account.username());

        assertThat(afterPassword.location()).isNull();
        assertThat(afterPassword.body()).contains("kc-otp-login-form");
    }

    @Test
    void Given_ARefusedPasskeyAssertion_When_ThePasswordFollows_Then_TheTotpIsStillRequired() throws Exception {
        var account = enrolTotp();
        var key = new SoftwareAuthenticator();
        account.browser().submit(key.register(account.next().body(), KeycloakFixture.baseUrl()));
        var browser = MfaTestSupport.proBrowser();
        passkeySignIn(browser, key, false);

        var login = browser.start();
        assertThat(login.body()).contains("kc-form-login");
        var afterPassword = browser.submit(OidcBrowser.fields("username", account.username(), "password", PASSWORD, "credentialId", ""));

        assertThat(afterPassword.location()).isNull();
        assertThat(afterPassword.body()).contains("kc-otp-login-form");
    }

    @Test
    void Given_AnMfaRequiredAccountWithoutTotp_When_SigningInByPassword_Then_EnrolmentBlocksTheSignIn() throws Exception {
        var username = MfaTestSupport.createUser(true);
        var browser = MfaTestSupport.proBrowser();

        var page = MfaTestSupport.password(browser, username);

        assertThat(page.location()).isNull();
        assertThat(page.body()).contains("kc-totp-settings-form");
        // L'annulation d'une action facultative ne permet pas d'éviter l'enrôlement obligatoire.
        var cancelled = browser.submit(OidcBrowser.fields("cancel-aia", "true"));
        assertThat(cancelled.location()).isNull();
    }

    @Test
    void Given_ThePlatformClients_When_APasswordGrantIsAttempted_Then_Refused() throws Exception {
        var username = MfaTestSupport.createUser(true);

        for (var client : new String[] {"healthy-pro-web", "healthy-pro-mobile", "healthy-backoffice"}) {
            var response = OidcBrowser.passwordGrant("professionals", client, username, PASSWORD, null);
            assertThat(response.statusCode()).as(client).isNotEqualTo(200);
        }
    }
}
