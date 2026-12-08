package ci.healthy.keycloak.sms;

import org.keycloak.Config;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.KeycloakSessionFactory;
import org.keycloak.provider.EnvironmentDependentProviderFactory;
import org.keycloak.services.resource.RealmResourceProvider;
import org.keycloak.services.resource.RealmResourceProviderFactory;

/**
 * Publie la ressource {@code sms-simulator}. Elle n'est enregistrée que si le simulateur est explicitement activé
 * ({@code spi-sms-sender-simulator-enabled=true}, voir {@link SimulatorSmsSenderProviderFactory}) : sinon la route
 * n'existe pas et répond 404 (D4, REV-11-001).
 */
public final class SmsSimulatorResourceProviderFactory implements RealmResourceProviderFactory, EnvironmentDependentProviderFactory {

    /** Segment de chemin de la ressource. */
    public static final String ID = "sms-simulator";

    @Override
    public boolean isSupported(Config.Scope config) {
        return SimulatorSmsSenderProviderFactory.isEnabled(Config.scope(SmsSenderSpi.NAME, SimulatorSmsSenderProviderFactory.ID));
    }

    @Override
    public RealmResourceProvider create(KeycloakSession session) {
        var active = session.getProvider(SmsSenderProvider.class) instanceof SimulatorSmsSender;
        var resource = new SmsSimulatorResource(active, SimulatorMessageBox.shared());
        return new RealmResourceProvider() {
            @Override
            public Object getResource() {
                return resource;
            }

            @Override
            public void close() {
            }
        };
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
