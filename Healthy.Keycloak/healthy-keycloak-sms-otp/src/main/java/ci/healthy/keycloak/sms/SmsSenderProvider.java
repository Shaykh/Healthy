package ci.healthy.keycloak.sms;

import org.keycloak.provider.Provider;

/** Fournisseur Keycloak d'un {@link SmsSender} (SPI {@code sms-sender}, D4). */
public interface SmsSenderProvider extends Provider, SmsSender {

    @Override
    default void close() {
    }
}
