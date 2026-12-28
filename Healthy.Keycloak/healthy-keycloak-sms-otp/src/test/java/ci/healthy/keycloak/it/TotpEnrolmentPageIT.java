package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import java.net.URI;
import java.net.URLEncoder;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.charset.StandardCharsets;
import java.util.regex.Pattern;
import org.junit.jupiter.api.Test;

/** Page d'enrôlement TOTP du thème {@code seneya-pro} : lien {@code otpauth://} pour le téléphone (ANO-15-014, D15, CT-16-029). */
class TotpEnrolmentPageIT {

    private static final Pattern OTPAUTH_LINK = Pattern.compile("id=\"hy-totp-add-to-app\"[^>]*href=\"([^\"]+)\"");
    private static final Pattern STYLESHEET = Pattern.compile("href=\"(/resources/[^\"]+\\.css)\"");

    @Test
    void Given_AFirstSignIn_When_TheEnrolmentPageIsShown_Then_TheOtpauthLinkCarriesTheSecretAndTheRealmPolicy() throws Exception {
        var username = MfaTestSupport.createUser(true);

        var page = MfaTestSupport.password(MfaTestSupport.proBrowser(), username);

        var secret = MfaTestSupport.totpSecret(page);
        var base32 = base32(secret.getBytes(StandardCharsets.UTF_8));
        var link = OTPAUTH_LINK.matcher(page.body());
        assertThat(link.find()).as("otpauth link").isTrue();
        assertThat(link.group(1).replace("&amp;", "&")).isEqualTo("otpauth://totp/Seneya%20Pro:"
                + URLEncoder.encode(username, StandardCharsets.UTF_8) + "?secret=" + base32
                + "&issuer=Seneya%20Pro&algorithm=SHA1&digits=6&period=30");
        assertThat(page.body()).contains("Ajouter à mon application d’authentification");
        // La clé à saisir reste affichée en secours ; le QR code reste le parcours principal.
        assertThat(page.body()).contains(base32.substring(0, 4) + " " + base32.substring(4, 8));
        assertThat(page.body()).contains("kc-totp-secret-qr-code");
        // Le secret n'apparaît que dans la page : ni journal, ni URL http.
        assertThat(KeycloakFixture.KEYCLOAK.getLogs()).doesNotContain(base32).doesNotContain(secret);
        assertThat(Pattern.compile("https?://[^\"' ]*" + base32).matcher(page.body()).find()).isFalse();
    }

    @Test
    void Given_TheProfessionalsTheme_When_TheSignInPageIsShown_Then_TheCharterStylesAndFontsAreServed() throws Exception {
        var page = MfaTestSupport.proBrowser().start();

        var sheets = STYLESHEET.matcher(page.body()).results().map(m -> m.group(1)).filter(s -> s.contains("/seneya-pro/")).toList();
        assertThat(sheets).anyMatch(s -> s.endsWith("design/dist/css/healthy-tokens.css"))
                .anyMatch(s -> s.endsWith("design/dist/css/healthy-fonts.css"))
                .anyMatch(s -> s.endsWith("css/seneya-pro.css"));
        for (var sheet : sheets) {
            assertThat(status(sheet)).as(sheet).isEqualTo(200);
        }
        var fonts = sheets.stream().filter(s -> s.endsWith("healthy-fonts.css")).findFirst().orElseThrow()
                .replace("dist/css/healthy-fonts.css", "fonts/web/lexend-latin-400.woff2");
        assertThat(status(fonts)).as(fonts).isEqualTo(200);
    }

    private static int status(String path) throws Exception {
        var request = HttpRequest.newBuilder(URI.create(KeycloakFixture.baseUrl() + path)).GET().build();
        return HttpClient.newHttpClient().send(request, HttpResponse.BodyHandlers.discarding()).statusCode();
    }

    private static String base32(byte[] data) {
        var alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var result = new StringBuilder();
        int buffer = 0;
        int bits = 0;
        for (var b : data) {
            buffer = (buffer << 8) | (b & 0xff);
            bits += 8;
            while (bits >= 5) {
                result.append(alphabet.charAt((buffer >> (bits - 5)) & 31));
                bits -= 5;
            }
        }
        if (bits > 0) {
            result.append(alphabet.charAt((buffer << (5 - bits)) & 31));
        }
        return result.toString();
    }
}
