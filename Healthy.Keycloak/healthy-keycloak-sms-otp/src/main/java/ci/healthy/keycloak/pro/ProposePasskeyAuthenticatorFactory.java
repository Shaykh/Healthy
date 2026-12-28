package ci.healthy.keycloak.pro;

import java.util.List;
import org.keycloak.Config;
import org.keycloak.authentication.Authenticator;
import org.keycloak.authentication.AuthenticatorFactory;
import org.keycloak.models.AuthenticationExecutionModel;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.KeycloakSessionFactory;
import org.keycloak.provider.ProviderConfigProperty;

/** Fabrique de {@link ProposePasskeyAuthenticator} (flux {@code pro-browser}). */
public final class ProposePasskeyAuthenticatorFactory implements AuthenticatorFactory {

    static final String PROVIDER_ID = "healthy-propose-passkey";

    private static final Authenticator INSTANCE = new ProposePasskeyAuthenticator();
    private static final AuthenticationExecutionModel.Requirement[] REQUIREMENTS = {
        AuthenticationExecutionModel.Requirement.REQUIRED, AuthenticationExecutionModel.Requirement.DISABLED
    };

    @Override
    public String getId() {
        return PROVIDER_ID;
    }

    @Override
    public Authenticator create(KeycloakSession session) {
        return INSTANCE;
    }

    @Override
    public String getDisplayType() {
        return "Seneya passkey enrolment proposal";
    }

    @Override
    public String getHelpText() {
        return "After a password and TOTP sign-in, proposes (once per browser, cancellable) to register a passkey.";
    }

    @Override
    public String getReferenceCategory() {
        return null;
    }

    @Override
    public boolean isConfigurable() {
        return false;
    }

    @Override
    public AuthenticationExecutionModel.Requirement[] getRequirementChoices() {
        return REQUIREMENTS.clone();
    }

    @Override
    public boolean isUserSetupAllowed() {
        return false;
    }

    @Override
    public List<ProviderConfigProperty> getConfigProperties() {
        return List.of();
    }

    @Override
    public void init(Config.Scope config) {
        // Rien à configurer.
    }

    @Override
    public void postInit(KeycloakSessionFactory factory) {
        // Aucune dépendance.
    }

    @Override
    public void close() {
        // Aucune ressource.
    }
}
