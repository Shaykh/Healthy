package ci.healthy.keycloak.pro;

import jakarta.ws.rs.core.NewCookie;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.HexFormat;
import org.jboss.logging.Logger;
import org.keycloak.authentication.AuthenticationFlowContext;
import org.keycloak.authentication.Authenticator;
import org.keycloak.authentication.AuthenticatorUtil;
import org.keycloak.models.Constants;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.RealmModel;
import org.keycloak.models.UserModel;
import org.keycloak.models.credential.OTPCredentialModel;
import org.keycloak.models.credential.WebAuthnCredentialModel;

/**
 * Propose l'enrôlement d'une clé d'accès après une connexion par mot de passe et TOTP (itération 16, D16). L'action requise
 * native ne sait pas être facultative : posée sur le compte, elle bloque la connexion jusqu'à l'enrôlement. Cet authentificateur
 * demande donc la même action comme le ferait l'application (paramètre {@code kc_action}), ce qui lui donne le bouton
 * « Annuler ». La proposition est faite une fois par navigateur (cookie), pour que chaque appareil d'un professionnel y ait droit.
 *
 * <p>Il ne porte aucun contrôle d'accès : il réussit toujours, y compris en cas d'erreur, et se place après les facteurs.</p>
 */
public final class ProposePasskeyAuthenticator implements Authenticator {

    static final String COOKIE_PREFIX = "SENEYA_PASSKEY_PROPOSED_";

    private static final Logger LOG = Logger.getLogger(ProposePasskeyAuthenticator.class);
    private static final String REGISTER_ACTION = "webauthn-register-passwordless";
    private static final int ONE_YEAR_SECONDS = 365 * 24 * 60 * 60;

    @Override
    public void authenticate(AuthenticationFlowContext context) {
        try {
            propose(context);
        } catch (RuntimeException e) {
            LOG.warn("Passkey enrolment could not be proposed", e);
        }
        context.success();
    }

    private static void propose(AuthenticationFlowContext context) {
        var authSession = context.getAuthenticationSession();
        if (authSession.getClientNote(Constants.KC_ACTION) != null) {
            return;
        }
        var used = AuthenticatorUtil.getAuthnCredentials(authSession);
        if (used.contains(WebAuthnCredentialModel.TYPE_PASSWORDLESS)) {
            return;
        }
        var user = context.getUser();
        // Mot de passe et TOTP : code saisi pendant cette connexion, ou enrôlement TOTP obligatoire qui précède l'action proposée.
        var totpAsked = used.contains(OTPCredentialModel.TYPE)
                || authSession.getRequiredActions().contains(UserModel.RequiredAction.CONFIGURE_TOTP.name())
                || user.getRequiredActionsStream().anyMatch(UserModel.RequiredAction.CONFIGURE_TOTP.name()::equals);
        if (!totpAsked) {
            return;
        }
        var cookie = COOKIE_PREFIX + digest(user.getId());
        if (context.getHttpRequest().getHttpHeaders().getCookies().containsKey(cookie)) {
            return;
        }
        authSession.setClientNote(Constants.KC_ACTION, REGISTER_ACTION);
        context.getSession().getContext().getHttpResponse().setCookieIfAbsent(new NewCookie.Builder(cookie)
                .value("1")
                .path("/realms/" + context.getRealm().getName() + "/")
                .maxAge(ONE_YEAR_SECONDS)
                .secure(true)
                .httpOnly(true)
                .sameSite(NewCookie.SameSite.LAX)
                .build());
    }

    /** Le nom du cookie ne porte pas l'identifiant du compte : un poste partagé garde une entrée par compte, anonyme. */
    private static String digest(String userId) {
        try {
            var hash = MessageDigest.getInstance("SHA-256").digest(userId.getBytes(StandardCharsets.UTF_8));
            return HexFormat.of().formatHex(hash, 0, 8);
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }

    @Override
    public void action(AuthenticationFlowContext context) {
        context.success();
    }

    @Override
    public boolean requiresUser() {
        return true;
    }

    @Override
    public boolean configuredFor(KeycloakSession session, RealmModel realm, UserModel user) {
        return true;
    }

    @Override
    public void setRequiredActions(KeycloakSession session, RealmModel realm, UserModel user) {
        // Aucune action imposée : la proposition vit dans la session d'authentification, pas sur le compte.
    }

    @Override
    public void close() {
        // Aucun état.
    }
}
