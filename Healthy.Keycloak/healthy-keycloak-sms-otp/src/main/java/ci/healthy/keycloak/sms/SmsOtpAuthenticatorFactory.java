package ci.healthy.keycloak.sms;

import java.util.List;
import org.keycloak.Config;
import org.keycloak.authentication.Authenticator;
import org.keycloak.authentication.AuthenticatorFactory;
import org.keycloak.models.AuthenticationExecutionModel.Requirement;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.KeycloakSessionFactory;
import org.keycloak.provider.ProviderConfigProperty;

/** Fabrique de l'authenticator OTP SMS, identifiant {@code healthy-sms-otp} (référencé par le flux du realm {@code patients}). */
public final class SmsOtpAuthenticatorFactory implements AuthenticatorFactory {

    /** Identifiant utilisé dans le flux de connexion du realm. */
    public static final String ID = "healthy-sms-otp";

    /** Option {@code spi-authenticator-healthy-sms-otp-max-sends-per-number} : envois par numéro et par heure (défaut 5, RG-002 ; relevé en développement seulement). */
    static final String MAX_SENDS_PER_NUMBER = "max-sends-per-number";
    /** Option {@code spi-authenticator-healthy-sms-otp-max-sends-per-address} : envois par adresse IP et par heure (défaut 20). */
    static final String MAX_SENDS_PER_ADDRESS = "max-sends-per-address";
    /** Option {@code spi-authenticator-healthy-sms-otp-max-sends-global} : envois par heure pour tout le realm (défaut 1000). */
    static final String MAX_SENDS_GLOBAL = "max-sends-global";
    /** Option {@code spi-authenticator-healthy-sms-otp-trusted-proxies} : adresses ou blocs CIDR des proxys dont l'en-tête {@code X-Forwarded-For} est cru (défaut : aucun). */
    static final String TRUSTED_PROXIES = "trusted-proxies";

    private SmsOtpAuthenticator authenticator = new SmsOtpAuthenticator();

    @Override
    public String getId() {
        return ID;
    }

    @Override
    public String getDisplayType() {
        return "Seneya SMS OTP";
    }

    @Override
    public String getReferenceCategory() {
        return "otp";
    }

    @Override
    public boolean isConfigurable() {
        return false;
    }

    @Override
    public Requirement[] getRequirementChoices() {
        return new Requirement[] {Requirement.REQUIRED};
    }

    @Override
    public boolean isUserSetupAllowed() {
        return false;
    }

    @Override
    public String getHelpText() {
        return "Signs a patient in with a one-time code sent by SMS; creates the account after the code is verified.";
    }

    @Override
    public List<ProviderConfigProperty> getConfigProperties() {
        return List.of();
    }

    @Override
    public Authenticator create(KeycloakSession session) {
        return authenticator;
    }

    @Override
    public void init(Config.Scope config) {
        authenticator = new SmsOtpAuthenticator(policyFrom(config), ClientAddressResolver.parse(config.get(TRUSTED_PROXIES, "")));
    }

    /** Politique de RG-002, avec les plafonds d'envoi lus dans la configuration du fournisseur. */
    static OtpPolicy policyFrom(Config.Scope config) {
        return OtpPolicy.defaults().withSendCeilings(
                config.getInt(MAX_SENDS_PER_NUMBER, OtpPolicy.DEFAULT_MAX_SENDS_PER_NUMBER),
                config.getInt(MAX_SENDS_PER_ADDRESS, OtpPolicy.DEFAULT_MAX_SENDS_PER_ADDRESS),
                config.getInt(MAX_SENDS_GLOBAL, OtpPolicy.DEFAULT_MAX_SENDS_GLOBAL));
    }

    @Override
    public void postInit(KeycloakSessionFactory factory) {
    }

    @Override
    public void close() {
    }
}
