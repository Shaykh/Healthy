package ci.healthy.keycloak.sms;

import org.keycloak.Config;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.KeycloakSessionFactory;
import org.keycloak.services.resource.RealmResourceProvider;
import org.keycloak.services.resource.RealmResourceProviderFactory;

/** Publie la ressource {@code sms-simulator} ; elle n'est active que si le fournisseur SMS configuré est le simulateur (D4). */
public final class SmsSimulatorResourceProviderFactory implements RealmResourceProviderFactory {

    /** Segment de chemin de la ressource. */
    public static final String ID = "sms-simulator";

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
