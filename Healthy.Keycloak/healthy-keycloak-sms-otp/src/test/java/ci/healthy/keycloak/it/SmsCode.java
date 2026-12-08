package ci.healthy.keycloak.it;

import java.io.IOException;
import java.net.URI;
import java.net.URLEncoder;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.charset.StandardCharsets;
import java.util.regex.Pattern;

/** Lecture du dernier code envoyé à un numéro par la ressource du simulateur (D4). */
final class SmsCode {

    private static final Pattern CODE = Pattern.compile("(?<!\\d)(\\d{6})(?!\\d)");

    private SmsCode() {
    }

    static String read(String phone) throws IOException, InterruptedException {
        KeycloakFixture.PHONES_USED.add(phone);
        var url = KeycloakFixture.baseUrl() + "/realms/patients/sms-simulator/messages?phone="
                + URLEncoder.encode(phone, StandardCharsets.UTF_8);
        HttpResponse<String> response = HttpClient.newHttpClient()
                .send(HttpRequest.newBuilder(URI.create(url)).GET().build(), HttpResponse.BodyHandlers.ofString());
        if (response.statusCode() != 200) {
            throw new IllegalStateException("Simulator answered " + response.statusCode());
        }
        var messages = new com.fasterxml.jackson.databind.ObjectMapper().readTree(response.body());
        var matcher = CODE.matcher(messages.get(messages.size() - 1).get("message").asText());
        if (!matcher.find()) {
            throw new IllegalStateException("No code in the last simulated message");
        }
        KeycloakFixture.CODES_SEEN.add(matcher.group(1));
        return matcher.group(1);
    }
}
