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

    /**
     * Retire l'entrée et la renvoie, de façon atomique : une seule requête concurrente obtient la valeur, les autres
     * reçoivent un résultat vide (consommation exclusive, REV-11-003).
     */
    Optional<Map<String, String>> take(String key);
}
