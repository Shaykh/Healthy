package ci.healthy.keycloak.sms;

import java.time.Clock;
import org.keycloak.Config;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.KeycloakSessionFactory;

/** Fabrique du simulateur SMS, identifiant {@code simulator} (D4). */
public final class SimulatorSmsSenderProviderFactory implements SmsSenderProviderFactory {

    /** Identifiant du simulateur : valeur de {@code spi-sms-sender-provider}. */
    public static final String ID = "simulator";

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
