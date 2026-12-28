package ci.healthy.keycloak.it;

import java.io.ByteArrayOutputStream;
import java.math.BigInteger;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.KeyPair;
import java.security.KeyPairGenerator;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.security.Signature;
import java.security.interfaces.ECPublicKey;
import java.security.spec.ECGenParameterSpec;
import java.util.Arrays;
import java.util.Base64;
import java.util.Map;
import java.util.regex.Pattern;

/**
 * Authentificateur WebAuthn logiciel des tests (ES256, attestation « none ») : il produit ce qu'un navigateur enverrait à
 * Keycloak à l'enrôlement et à la connexion par clé d'accès, sans dépendance supplémentaire (JDK seul).
 */
final class SoftwareAuthenticator {

    private static final Base64.Encoder URL = Base64.getUrlEncoder().withoutPadding();
    private static final int USER_PRESENT = 0x01;
    private static final int USER_VERIFIED = 0x04;
    private static final int ATTESTED_DATA = 0x40;

    private final KeyPair keys;
    private final byte[] credentialId = new byte[32];
    private String userHandle;
    private int counter;

    SoftwareAuthenticator() throws GeneralSecurityException {
        var generator = KeyPairGenerator.getInstance("EC");
        generator.initialize(new ECGenParameterSpec("secp256r1"));
        keys = generator.generateKeyPair();
        new SecureRandom().nextBytes(credentialId);
    }

    /** Valeur d'une chaîne JavaScript {@code nom : "..."} de la page (arguments de la cérémonie WebAuthn). */
    static String scriptValue(String page, String name) {
        var matcher = Pattern.compile("\\b" + name + "\\s*:\\s*\"([^\"]*)\"").matcher(page);
        if (!matcher.find()) {
            throw new IllegalStateException("No " + name + " in the WebAuthn page");
        }
        return matcher.group(1).replace("\\/", "/");
    }

    /** Champs du formulaire d'enrôlement. */
    Map<String, String> register(String registrationPage, String origin) throws GeneralSecurityException {
        userHandle = scriptValue(registrationPage, "userid");
        var clientData = clientData("webauthn.create", scriptValue(registrationPage, "challenge"), origin);
        var authData = authenticatorData(scriptValue(registrationPage, "rpId"), USER_PRESENT | USER_VERIFIED | ATTESTED_DATA, true);
        var attestation = new ByteArrayOutputStream();
        attestation.write(0xa3);
        text(attestation, "fmt");
        text(attestation, "none");
        text(attestation, "attStmt");
        attestation.write(0xa0);
        text(attestation, "authData");
        bytes(attestation, authData);
        return OidcBrowser.fields(
                "clientDataJSON", URL.encodeToString(clientData),
                "attestationObject", URL.encodeToString(attestation.toByteArray()),
                "publicKeyCredentialId", URL.encodeToString(credentialId),
                "authenticatorLabel", "Clé de test",
                "transports", "internal",
                "error", "");
    }

    /** Champs de la connexion par clé d'accès ; {@code userVerified} à faux simule un appareil sans empreinte ni code. */
    Map<String, String> authenticate(String loginPage, String origin, boolean userVerified) throws GeneralSecurityException {
        var clientData = clientData("webauthn.get", scriptValue(loginPage, "challenge"), origin);
        var authData = authenticatorData(scriptValue(loginPage, "rpId"), USER_PRESENT | (userVerified ? USER_VERIFIED : 0), false);
        var signature = Signature.getInstance("SHA256withECDSA");
        signature.initSign(keys.getPrivate());
        signature.update(authData);
        signature.update(sha256(clientData));
        return OidcBrowser.fields(
                "clientDataJSON", URL.encodeToString(clientData),
                "authenticatorData", URL.encodeToString(authData),
                "signature", URL.encodeToString(signature.sign()),
                "credentialId", URL.encodeToString(credentialId),
                "userHandle", userHandle);
    }

    private static byte[] clientData(String type, String challenge, String origin) {
        return ("{\"type\":\"" + type + "\",\"challenge\":\"" + challenge + "\",\"origin\":\"" + origin + "\",\"crossOrigin\":false}")
                .getBytes(StandardCharsets.UTF_8);
    }

    private byte[] authenticatorData(String rpId, int flags, boolean attested) throws GeneralSecurityException {
        var data = new ByteArrayOutputStream();
        data.writeBytes(sha256(rpId.getBytes(StandardCharsets.UTF_8)));
        data.write(flags);
        data.writeBytes(ByteBuffer.allocate(4).putInt(++counter).array());
        if (attested) {
            data.writeBytes(new byte[16]);
            data.writeBytes(ByteBuffer.allocate(2).putShort((short) credentialId.length).array());
            data.writeBytes(credentialId);
            var point = ((ECPublicKey) keys.getPublic()).getW();
            // Clé COSE : {1: 2 (EC2), 3: -7 (ES256), -1: 1 (P-256), -2: x, -3: y}
            data.writeBytes(new byte[] {(byte) 0xa5, 0x01, 0x02, 0x03, 0x26, 0x20, 0x01, 0x21});
            bytes(data, coordinate(point.getAffineX()));
            data.write(0x22);
            bytes(data, coordinate(point.getAffineY()));
        }
        return data.toByteArray();
    }

    private static byte[] coordinate(BigInteger value) {
        var raw = value.toByteArray();
        var result = new byte[32];
        var length = Math.min(raw.length, 32);
        System.arraycopy(raw, raw.length - length, result, 32 - length, length);
        return result;
    }

    private static void text(ByteArrayOutputStream out, String value) {
        var raw = value.getBytes(StandardCharsets.UTF_8);
        out.write(0x60 | raw.length);
        out.writeBytes(raw);
    }

    private static void bytes(ByteArrayOutputStream out, byte[] value) {
        if (value.length < 24) {
            out.write(0x40 | value.length);
        } else if (value.length < 256) {
            out.write(0x58);
            out.write(value.length);
        } else {
            out.write(0x59);
            out.writeBytes(Arrays.copyOfRange(ByteBuffer.allocate(4).putInt(value.length).array(), 2, 4));
        }
        out.writeBytes(value);
    }

    private static byte[] sha256(byte[] value) throws GeneralSecurityException {
        return MessageDigest.getInstance("SHA-256").digest(value);
    }
}
