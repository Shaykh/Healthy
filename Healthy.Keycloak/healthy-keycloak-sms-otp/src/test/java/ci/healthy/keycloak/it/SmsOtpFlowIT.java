package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import ci.healthy.keycloak.it.OidcBrowser.Page;
import com.fasterxml.jackson.databind.JsonNode;
import java.io.IOException;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.net.URLEncoder;
import java.nio.charset.StandardCharsets;
import java.util.regex.Pattern;
import org.junit.jupiter.api.MethodOrderer;
import org.junit.jupiter.api.Order;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.TestMethodOrder;
import org.keycloak.admin.client.Keycloak;

/**
 * Inscription et connexion par OTP SMS contre un Keycloak réel (image épinglée, fournisseur chargé, realm {@code patients}
 * importé) : CT-11-001 à CT-11-004. Le code est lu par la ressource du simulateur.
 */
@TestMethodOrder(MethodOrderer.OrderAnnotation.class)
class SmsOtpFlowIT {

    private static final String REDIRECT = "http://localhost:4201/callback";

    private static OidcBrowser browser() {
        return new OidcBrowser("patients", "healthy-patient-web", REDIRECT);
    }

    private static String readCode(String phone) throws IOException, InterruptedException {
        return SmsCode.read(phone);
    }

    private static String wrongCodeFor(String code) {
        return code.equals("000000") ? "111111" : "000000";
    }

    private static Keycloak admin() {
        return KeycloakFixture.KEYCLOAK.getKeycloakAdminClient();
    }

    @Test
    @Order(1)
    void Given_NewNumber_When_CodeEntered_Then_AccountCreatedWithPatientRoleAndSessionOpened() throws Exception {
        var phone = "+2250700000101";
        var browser = browser();
        browser.start();
        var codePage = browser.submit(OidcBrowser.fields("phone", phone));
        assertThat(codePage.body()).contains("kc-sms-code-form");
        // Le compte n'existe pas avant la vérification du code.
        assertThat(admin().realm("patients").users().searchByUsername(phone, true)).isEmpty();

        var result = browser.submit(OidcBrowser.fields("code", readCode(phone)));

        assertThat(result.redirectsTo(REDIRECT)).isTrue();
        var tokens = browser.exchangeCode(result);
        JsonNode claims = OidcBrowser.claims(tokens.get("access_token").asText());
        assertThat(claims.get("preferred_username").asText()).isEqualTo(phone);
        assertThat(claims.get("realm_access").get("roles").toString()).contains("patient");
        assertThat(claims.get("aud").toString()).contains("healthy-api");
        var users = admin().realm("patients").users().searchByUsername(phone, true);
        assertThat(users).hasSize(1);
        assertThat(admin().realm("patients").users().get(users.get(0).getId()).roles().realmLevel().listEffective())
                .extracting(r -> r.getName()).contains("patient");
    }

    @Test
    @Order(2)
    void Given_InvalidNumber_When_Submitted_Then_RefusedAndNoSmsSent() throws Exception {
        var browser = browser();
        browser.start();

        var page = browser.submit(OidcBrowser.fields("phone", "0700000102"));

        assertThat(page.body()).contains("kc-sms-phone-form").contains("Numéro invalide");
        var url = KeycloakFixture.baseUrl() + "/realms/patients/sms-simulator/messages?phone=%2B2250700000102";
        var response = HttpClient.newHttpClient().send(HttpRequest.newBuilder(URI.create(url)).GET().build(), HttpResponse.BodyHandlers.ofString());
        assertThat(response.body()).isEqualTo("[]");
    }

    @Test
    @Order(3)
    void Given_ExistingNumber_When_SignedInTwice_Then_NoSecondAccount() throws Exception {
        var phone = "+2250700000000"; // patient de démonstration importé avec le realm
        for (int i = 0; i < 2; i++) {
            var browser = browser();
            browser.start();
            browser.submit(OidcBrowser.fields("phone", phone));
            var result = browser.submit(OidcBrowser.fields("code", readCode(phone)));
            assertThat(result.redirectsTo(REDIRECT)).isTrue();
        }

        assertThat(admin().realm("patients").users().searchByUsername(phone, true)).hasSize(1);
    }

    @Test
    @Order(4)
    void Given_ThreeWrongCodes_When_RightCodeEntered_Then_RefusedUntilNewCodeRequested() throws Exception {
        var phone = "+2250700000103";
        var browser = browser();
        browser.start();
        browser.submit(OidcBrowser.fields("phone", phone));
        var firstCode = readCode(phone);
        var wrong = wrongCodeFor(firstCode);

        assertThat(browser.submit(OidcBrowser.fields("code", wrong)).body()).contains("Code incorrect").contains("2 essai");
        assertThat(browser.submit(OidcBrowser.fields("code", wrong)).body()).contains("1 essai");
        assertThat(browser.submit(OidcBrowser.fields("code", wrong)).body()).contains("Trois codes incorrects");
        assertThat(browser.submit(OidcBrowser.fields("code", firstCode)).body()).contains("expir");

        browser.submit(OidcBrowser.fields("resend", "true"));
        var result = browser.submit(OidcBrowser.fields("code", readCode(phone)));
        assertThat(result.redirectsTo(REDIRECT)).isTrue();
    }

    @Test
    @Order(5)
    void Given_FiveCodesSent_When_SixthRequested_Then_RefusedWithRetryTime() throws Exception {
        var phone = "+2250700000104";
        var browser = browser();
        browser.start();
        browser.submit(OidcBrowser.fields("phone", phone));
        for (int i = 0; i < 4; i++) {
            assertThat(browser.submit(OidcBrowser.fields("resend", "true")).body()).contains("kc-sms-code-form");
        }

        var sixth = browser.submit(OidcBrowser.fields("resend", "true"));

        assertThat(sixth.body()).contains("kc-sms-phone-form").contains("Trop de codes").contains("UTC");
        readCode(phone);
    }

    @Test
    @Order(Integer.MAX_VALUE)
    void Given_CompletedFlows_When_ReadingContainerLogs_Then_NoCodeNorFullPhoneNumber() {
        var logs = KeycloakFixture.KEYCLOAK.getLogs();

        assertThat(KeycloakFixture.CODES_SEEN).isNotEmpty();
        assertThat(logs).contains("SMS OTP sent to");
        for (var code : KeycloakFixture.CODES_SEEN) {
            assertThat(Pattern.compile("(?<!\\d)" + code + "(?!\\d)").matcher(logs).find())
                    .as("code %s must not appear in the Keycloak logs", code).isFalse();
        }
        for (var phone : KeycloakFixture.PHONES_USED) {
            assertThat(logs).as("phone %s must be masked in the logs", phone).doesNotContain(phone).doesNotContain(phone.substring(4));
        }
    }
}
