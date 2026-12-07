package ci.healthy.keycloak.sms;

import java.time.Duration;
import java.util.Map;
import java.util.Optional;

/** Stockage clé-valeur à durée de vie bornée des compteurs et des codes (partagé entre les nœuds en production). */
public interface OtpStateStore {

    /** Lit l'entrée, vide si elle n'existe pas ou a expiré. */
    Optional<Map<String, String>> get(String key);

    /** Écrit l'entrée avec une durée de vie ; elle disparaît ensuite. */
    void put(String key, Duration timeToLive, Map<String, String> value);

    /** Supprime l'entrée. */
    void remove(String key);
}
