package ci.healthy.keycloak.it;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import java.io.IOException;
import java.net.CookieHandler;
import java.net.URI;
import java.net.URLDecoder;
import java.net.URLEncoder;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.util.Base64;
import java.util.List;
import java.util.concurrent.ConcurrentHashMap;
import java.util.LinkedHashMap;
import java.util.Map;
import java.util.regex.Pattern;
import java.util.stream.Collectors;

/** Navigateur minimal : joue le flux d'autorisation OIDC (code, PKCE) contre Keycloak en suivant les redirections à la main. */
final class OidcBrowser {

    /** Réponse d'une étape : statut, corps et, pour une redirection, l'adresse cible. */
    record Page(int status, String body, String location) {
        boolean redirectsTo(String prefix) {
            return location != null && location.startsWith(prefix);
        }
    }

    private static final ObjectMapper JSON = new ObjectMapper();
    private static final Pattern FORM_ACTION = Pattern.compile("<form[^>]*action=\"([^\"]*)\"");
    private static final Pattern REGISTRATION_LINK = Pattern.compile("href=\"([^\"]*login-actions/registration[^\"]*)\"");

    private final LocalCookieJar cookieJar = new LocalCookieJar();
    private final HttpClient http = HttpClient.newBuilder().cookieHandler(cookieJar)
            .followRedirects(HttpClient.Redirect.NEVER).build();
    private final String realm;
    private final String clientId;
    private final String redirectUri;
    private final String verifier;
    private final String baseUrl;
    private final Map<String, String> extraHeaders = new LinkedHashMap<>();
    private String formAction;

    OidcBrowser(String realm, String clientId, String redirectUri) {
        this(KeycloakFixture.baseUrl(), realm, clientId, redirectUri);
    }

    /** Navigateur dirigé vers un autre Keycloak que celui de {@link KeycloakFixture} (conteneur à la configuration particulière). */
    OidcBrowser(String baseUrl, String realm, String clientId, String redirectUri) {
        this.baseUrl = baseUrl;
        this.realm = realm;
        this.clientId = clientId;
        this.redirectUri = redirectUri;
        var bytes = new byte[32];
        new SecureRandom().nextBytes(bytes);
        this.verifier = Base64.getUrlEncoder().withoutPadding().encodeToString(bytes);
    }

    /** Ajoute un en-tête à tous les envois de formulaire (ex. {@code X-Forwarded-For}, REV-11-011). */
    OidcBrowser withHeader(String name, String value) {
        extraHeaders.put(name, value);
        return this;
    }

    /** Ouvre la page d'autorisation (première page du formulaire de connexion). */
    Page start() throws IOException, InterruptedException {
        var challenge = Base64.getUrlEncoder().withoutPadding().encodeToString(sha256(verifier));
        var url = baseUrl + "/realms/" + realm + "/protocol/openid-connect/auth?client_id=" + enc(clientId)
                + "&redirect_uri=" + enc(redirectUri) + "&response_type=code&scope=openid&state=s&code_challenge=" + challenge
                + "&code_challenge_method=S256";
        return follow(send(HttpRequest.newBuilder(URI.create(url)).GET().build()));
    }

    /** Suit le lien « S\'inscrire » de la page de connexion reçue et renvoie le formulaire d\'inscription (le formulaire courant devient celui-ci). */
    Page openRegistration(Page loginPage) throws IOException, InterruptedException {
        var matcher = REGISTRATION_LINK.matcher(loginPage.body());
        if (!matcher.find()) {
            throw new IllegalStateException("No registration link on the login page");
        }
        var url = matcher.group(1).replace("&amp;", "&");
        var target = URI.create(baseUrl + "/").resolve(url);
        return follow(send(HttpRequest.newBuilder(target).GET().build()));
    }

    /** Ouvre une adresse (lien d'un e-mail ou d'une page) dans ce navigateur, avec ses cookies. */
    Page open(String url) throws IOException, InterruptedException {
        var target = URI.create(baseUrl + "/").resolve(url.replace("&amp;", "&"));
        return follow(send(HttpRequest.newBuilder(target).GET().build()));
    }

    /** Oublie la session de connexion (déconnexion) en gardant les autres cookies du navigateur. */
    void signOut() {
        cookieJar.removeSession();
    }

    /** Envoie le formulaire courant (l'action est lue dans la dernière page reçue). */
    Page submit(Map<String, String> fields) throws IOException, InterruptedException {
        var body = fields.entrySet().stream().map(e -> enc(e.getKey()) + "=" + enc(e.getValue()))
                .collect(Collectors.joining("&"));
        var builder = HttpRequest.newBuilder(URI.create(formAction)).header("Content-Type", "application/x-www-form-urlencoded");
        extraHeaders.forEach(builder::header);
        return follow(send(builder.POST(HttpRequest.BodyPublishers.ofString(body)).build()));
    }

    /** Échange le code d'autorisation de la redirection finale contre les jetons. */
    JsonNode exchangeCode(Page redirect) throws IOException, InterruptedException {
        var query = URI.create(redirect.location()).getRawQuery();
        String code = null;
        for (var pair : query.split("&")) {
            if (pair.startsWith("code=")) {
                code = URLDecoder.decode(pair.substring(5), StandardCharsets.UTF_8);
            }
        }
        var form = "grant_type=authorization_code&client_id=" + enc(clientId) + "&redirect_uri=" + enc(redirectUri)
                + "&code=" + enc(code) + "&code_verifier=" + enc(verifier);
        var request = HttpRequest.newBuilder(URI.create(tokenEndpoint(realm))).header("Content-Type", "application/x-www-form-urlencoded")
                .POST(HttpRequest.BodyPublishers.ofString(form)).build();
        var response = http.send(request, HttpResponse.BodyHandlers.ofString());
        if (response.statusCode() != 200) {
            throw new IllegalStateException("Token request failed: " + response.statusCode() + " " + response.body());
        }
        return JSON.readTree(response.body());
    }

    static String tokenEndpoint(String realm) {
        return KeycloakFixture.baseUrl() + "/realms/" + realm + "/protocol/openid-connect/token";
    }

    /** Décode la charge utile d'un jeton (sans vérifier la signature : le test lit ce que Keycloak a émis). */
    static JsonNode claims(String jwt) throws IOException {
        return JSON.readTree(Base64.getUrlDecoder().decode(jwt.split("\\.")[1]));
    }

    /** Jeton d'accès obtenu par mot de passe (clients qui l'autorisent : développement et E2E seulement). */
    static String passwordGrantAccessToken(String realm, String clientId, String username, String password)
            throws IOException, InterruptedException {
        var form = "grant_type=password&client_id=" + enc(clientId) + "&username=" + enc(username) + "&password=" + enc(password);
        var request = HttpRequest.newBuilder(URI.create(tokenEndpoint(realm))).header("Content-Type", "application/x-www-form-urlencoded")
                .POST(HttpRequest.BodyPublishers.ofString(form)).build();
        var response = HttpClient.newHttpClient().send(request, HttpResponse.BodyHandlers.ofString());
        if (response.statusCode() != 200) {
            throw new IllegalStateException("Password grant failed: " + response.statusCode() + " " + response.body());
        }
        return JSON.readTree(response.body()).get("access_token").asText();
    }

    /** Flux par mot de passe brut : renvoie la réponse du point de terminaison de jeton, quel que soit son statut. */
    static HttpResponse<String> passwordGrant(String realm, String clientId, String username, String password, String scope)
            throws IOException, InterruptedException {
        var form = "grant_type=password&client_id=" + enc(clientId) + "&username=" + enc(username) + "&password=" + enc(password)
                + (scope == null ? "" : "&scope=" + enc(scope));
        var request = HttpRequest.newBuilder(URI.create(tokenEndpoint(realm))).header("Content-Type", "application/x-www-form-urlencoded")
                .POST(HttpRequest.BodyPublishers.ofString(form)).build();
        return HttpClient.newHttpClient().send(request, HttpResponse.BodyHandlers.ofString());
    }

    private HttpResponse<String> send(HttpRequest request) throws IOException, InterruptedException {
        return http.send(request, HttpResponse.BodyHandlers.ofString());
    }

    /** Suit les redirections jusqu'à la redirection finale vers l'application (non suivie) ou une page. */
    private Page follow(HttpResponse<String> response) throws IOException, InterruptedException {
        var current = response;
        for (int hop = 0; hop < 10; hop++) {
            var location = current.headers().firstValue("Location").orElse(null);
            if (current.statusCode() / 100 != 3 || location == null) {
                var matcher = FORM_ACTION.matcher(current.body());
                if (matcher.find()) {
                    formAction = matcher.group(1).replace("&amp;", "&");
                }
                return new Page(current.statusCode(), current.body(), null);
            }
            if (location.startsWith(redirectUri)) {
                return new Page(current.statusCode(), current.body(), location);
            }
            current = send(HttpRequest.newBuilder(current.uri().resolve(location)).GET().build());
        }
        throw new IllegalStateException("Too many redirects");
    }

    private static byte[] sha256(String value) {
        try {
            return MessageDigest.getInstance("SHA-256").digest(value.getBytes(StandardCharsets.US_ASCII));
        } catch (java.security.NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }

    private static String enc(String value) {
        return URLEncoder.encode(value, StandardCharsets.UTF_8);
    }

    /** Aide de test : paramètres d'un dictionnaire ordonné. */
    static Map<String, String> fields(String... keyValues) {
        var map = new LinkedHashMap<String, String>();
        for (int i = 0; i < keyValues.length; i += 2) {
            map.put(keyValues[i], keyValues[i + 1]);
        }
        return map;
    }

    /**
     * Pot à cookies du test : Keycloak 26 marque ses cookies {@code Secure; SameSite=None} même en HTTP, et {@code java.net.CookieManager}
     * ne renvoie jamais un cookie {@code Secure} sur {@code http://} (les navigateurs font exception pour {@code localhost}). Ce pot garde donc les
     * cookies par nom, sans tenir compte de {@code Secure} ni du chemin (un seul realm par navigateur).
     */
    private static final class LocalCookieJar extends CookieHandler {
        private final Map<String, String> cookies = new ConcurrentHashMap<>();

        /** Retire les cookies de session de Keycloak (identité SSO et authentification en cours). */
        void removeSession() {
            cookies.keySet().removeIf(name -> name.startsWith("KEYCLOAK_") || name.startsWith("AUTH_SESSION") || name.startsWith("KC_"));
        }

        @Override
        public Map<String, List<String>> get(URI uri, Map<String, List<String>> requestHeaders) {
            if (cookies.isEmpty()) {
                return Map.of();
            }
            return Map.of("Cookie", List.of(cookies.entrySet().stream().map(e -> e.getKey() + "=" + e.getValue()).collect(Collectors.joining("; "))));
        }

        @Override
        public void put(URI uri, Map<String, List<String>> responseHeaders) {
            for (var header : responseHeaders.entrySet()) {
                if (header.getKey() == null || !"Set-Cookie".equalsIgnoreCase(header.getKey())) {
                    continue;
                }
                for (var raw : header.getValue()) {
                    var pair = raw.split(";", 2)[0];
                    var separator = pair.indexOf('=');
                    if (separator < 0) {
                        continue;
                    }
                    var name = pair.substring(0, separator).trim();
                    var value = pair.substring(separator + 1).trim();
                    var lower = raw.toLowerCase();
                    if (value.isEmpty() || lower.contains("max-age=0") || lower.contains("1970")) {
                        cookies.remove(name);
                    } else {
                        cookies.put(name, value);
                    }
                }
            }
        }
    }
}
