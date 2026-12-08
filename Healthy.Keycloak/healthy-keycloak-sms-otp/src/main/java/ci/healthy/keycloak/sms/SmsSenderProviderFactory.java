package ci.healthy.keycloak.sms;

import org.keycloak.provider.ProviderFactory;

/** Fabrique d'un {@link SmsSenderProvider} ; l'identifiant est la valeur de l'option {@code spi-sms-sender-provider}. */
public interface SmsSenderProviderFactory extends ProviderFactory<SmsSenderProvider> {
}
