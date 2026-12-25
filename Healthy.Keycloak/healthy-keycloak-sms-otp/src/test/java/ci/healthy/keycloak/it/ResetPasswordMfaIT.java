package ci.healthy.keycloak.it;

import static ci.healthy.keycloak.it.MfaTestSupport.PRO_REDIRECT;
import static org.assertj.core.api.Assertions.assertThat;

import java.util.regex.Pattern;
import org.junit.jupiter.api.Test;

/**
 * « Mot de passe oublié » et second facteur : la réinitialisation (accès à la boîte aux lettres) ne doit ouvrir aucune session
 * à un compte {@code mfa_required} sans code TOTP, ni permettre de remplacer son TOTP (itération 16, D16).
 */
class ResetPasswordMfaIT {

    private static final Pattern RESET_LINK = Pattern.compile("href=\"([^\"]*login-actions/reset-credentials[^\"]*)\"");
    private static final String NEW_PASSWORD = "Another-Dev-Pass-9!";

    @Test
    void Given_AnMfaRequiredAccountWithoutTotp_When_ResettingThePassword_Then_NoSessionIsOpenedBeforeTotpEnrolment() throws Exception {
        var username = MfaTestSupport.createUser(true);
        var browser = MfaTestSupport.proBrowser();

        var page = openResetLink(browser, username);
        var enrolled = false;
        for (var step = 0; step < 4 && page.location() == null; step++) {
            if (page.body().contains("kc-totp-settings-form")) {
                page = MfaTestSupport.enrolTotp(browser, page, MfaTestSupport.totpSecret(page));
                enrolled = true;
            } else if (page.body().contains("password-new")) {
                page = browser.submit(OidcBrowser.fields("password-new", NEW_PASSWORD, "password-confirm", NEW_PASSWORD));
            } else {
                break;
            }
        }

        assertThat(enrolled).as("a TOTP was enrolled before the session: %s", page.location()).isTrue();
        assertThat(MfaTestSupport.credentialTypes(username)).contains("otp");
    }

    @Test
    void Given_AnMfaRequiredAccountWithTotp_When_ResettingThePassword_Then_TheCurrentTotpIsStillRequired() throws Exception {
        assertCurrentTotpRequired(MfaTestSupport.createUser(true), true);
    }

    @Test
    void Given_AnOptionalAccountWithTotp_When_ResettingThePassword_Then_TheCurrentTotpIsStillRequired() throws Exception {
        assertCurrentTotpRequired(MfaTestSupport.createUser(false), false);
    }

    @Test
    void Given_AnOptionalAccountWithoutTotp_When_ResettingThePassword_Then_NoSecondFactorIsAsked() throws Exception {
        var username = MfaTestSupport.createUser(false);
        var browser = MfaTestSupport.proBrowser();

        var page = openResetLink(browser, username);

        assertThat(page.body()).contains("password-new");
        var done = browser.submit(OidcBrowser.fields("password-new", NEW_PASSWORD, "password-confirm", NEW_PASSWORD));
        assertThat(done.redirectsTo(PRO_REDIRECT)).isTrue();
    }

    private static void assertCurrentTotpRequired(String username, boolean mfaRequired) throws Exception {
        String secret;
        if (mfaRequired) {
            var enrolment = MfaTestSupport.proBrowser();
            var enrolmentPage = MfaTestSupport.password(enrolment, username);
            secret = MfaTestSupport.totpSecret(enrolmentPage);
            MfaTestSupport.enrolTotp(enrolment, enrolmentPage, secret);
        } else {
            secret = MfaTestSupport.configureTotp(username);
        }
        var browser = MfaTestSupport.proBrowser();

        var page = openResetLink(browser, username);

        assertThat(page.location()).as("no redirect to the application").isNull();
        // Ni ré-enrôlement d'un autre TOTP, ni nouveau mot de passe avec le seul accès à la messagerie.
        assertThat(page.body()).contains("kc-otp-login-form").doesNotContain("kc-totp-settings-form").doesNotContain("password-new");
        var wrong = browser.submit(OidcBrowser.fields("otp", "000000"));
        assertThat(wrong.location()).isNull();
        assertThat(wrong.body()).contains("kc-otp-login-form");

        var accepted = browser.submit(OidcBrowser.fields("otp", MfaTestSupport.nextTotp(secret)));
        assertThat(accepted.body()).contains("password-new");
        var done = browser.submit(OidcBrowser.fields("password-new", NEW_PASSWORD, "password-confirm", NEW_PASSWORD));
        assertThat(done.redirectsTo(PRO_REDIRECT)).isTrue();
    }

    /** Déroule « Mot de passe oublié » jusqu'à la page ouverte par le lien de l'e-mail. */
    private static OidcBrowser.Page openResetLink(OidcBrowser browser, String username) throws Exception {
        var login = browser.start();
        var link = RESET_LINK.matcher(login.body());
        assertThat(link.find()).isTrue();
        browser.open(link.group(1));
        browser.submit(OidcBrowser.fields("username", username));
        return browser.open(MfaTestSupport.awaitLinkSentTo(username));
    }
}
