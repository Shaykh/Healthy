package ci.healthy.keycloak.sms;

import java.time.Clock;
import org.keycloak.Config;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.KeycloakSessionFactory;
import org.keycloak.provider.EnvironmentDependentProviderFactory;

/**
 * Fabrique du simulateur SMS, identifiant {@code simulator} (D4). Le simulateur n'est enregistré que sur activation
 * explicite : {@code spi-sms-sender-simulator-enabled=true} (variable {@code KC_SPI_SMS_SENDER__SIMULATOR__ENABLED}), faux
 * par défaut (REV-11-001). Sans lui, aucun fournisseur {@code sms-sender} n'existe et l'authenticator échoue proprement.
 */
public final class SimulatorSmsSenderProviderFactory implements SmsSenderProviderFactory, EnvironmentDependentProviderFactory {

    /** Identifiant du simulateur : valeur de {@code spi-sms-sender-provider}. */
    public static final String ID = "simulator";

    /** Option d'activation, lue dans la portée {@code spi-sms-sender-simulator-*}. */
    public static final String ENABLED_OPTION = "enabled";

    /**
     * Indique si l'option d'activation est positionnée dans la portée donnée.
     *
     * @param config portée de configuration du simulateur
     * @return vrai seulement si {@code enabled=true} est configuré explicitement
     */
    public static boolean isEnabled(Config.Scope config) {
        return config != null && config.getBoolean(ENABLED_OPTION, false);
    }

    @Override
    public boolean isSupported(Config.Scope config) {
        return isEnabled(config);
    }

    @Override
    public SmsSenderProvider create(KeycloakSession session) {
        return new SimulatorSmsSender(SimulatorMessageBox.shared(), Clock.systemUTC());
    }

    @Override
    public void init(Config.Scope config) {
    }

    @Override
    public void postInit(KeycloakSessionFactory factory) {
    }

    @Override
    public void close() {
    }

    @Override
    public String getId() {
        return ID;
    }
}
