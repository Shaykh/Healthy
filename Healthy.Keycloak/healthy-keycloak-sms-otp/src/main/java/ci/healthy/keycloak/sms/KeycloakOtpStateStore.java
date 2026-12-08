package ci.healthy.keycloak.sms;

import java.time.Duration;
import java.util.Map;
import java.util.Optional;
import org.keycloak.models.SingleUseObjectProvider;

/**
 * {@link OtpStateStore} adossé au stockage à usage unique de Keycloak : partagé entre les nœuds (les limites tiennent avec
 * plusieurs instances) et à durée de vie bornée (D3).
 */
public final class KeycloakOtpStateStore implements OtpStateStore {

    private final SingleUseObjectProvider singleUseObjects;

    public KeycloakOtpStateStore(SingleUseObjectProvider singleUseObjects) {
        this.singleUseObjects = singleUseObjects;
    }

    @Override
    public Optional<Map<String, String>> get(String key) {
        return Optional.ofNullable(singleUseObjects.get(key));
    }

    @Override
    public void put(String key, Duration timeToLive, Map<String, String> value) {
        // Remplace une éventuelle entrée précédente : put() est sans effet si la clé existe déjà dans certaines versions.
        singleUseObjects.remove(key);
        singleUseObjects.put(key, Math.max(1, timeToLive.toSeconds()), value);
    }

    @Override
    public void remove(String key) {
        singleUseObjects.remove(key);
    }

    @Override
    public Optional<Map<String, String>> take(String key) {
        // SingleUseObjectProvider.remove renvoie atomiquement la valeur retirée, null si l'entrée est absente ou déjà prise.
        return Optional.ofNullable(singleUseObjects.remove(key));
    }
}
