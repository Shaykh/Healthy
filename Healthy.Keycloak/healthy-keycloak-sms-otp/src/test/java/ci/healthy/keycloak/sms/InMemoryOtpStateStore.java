package ci.healthy.keycloak.sms;

import java.time.Clock;
import java.time.Duration;
import java.time.Instant;
import java.util.HashMap;
import java.util.Map;
import java.util.Optional;

/** Stockage en mémoire, synchronisé, qui respecte les durées de vie selon l'horloge de test. */
final class InMemoryOtpStateStore implements OtpStateStore {

    private record Entry(Instant expiresAt, Map<String, String> value) {
    }

    private final Clock clock;
    private final Map<String, Entry> entries = new HashMap<>();

    InMemoryOtpStateStore(Clock clock) {
        this.clock = clock;
    }

    @Override
    public synchronized Optional<Map<String, String>> get(String key) {
        var entry = entries.get(key);
        if (entry == null || !clock.instant().isBefore(entry.expiresAt())) {
            entries.remove(key);
            return Optional.empty();
        }
        return Optional.of(new HashMap<>(entry.value()));
    }

    @Override
    public synchronized void put(String key, Duration timeToLive, Map<String, String> value) {
        entries.put(key, new Entry(clock.instant().plus(timeToLive), new HashMap<>(value)));
    }

    @Override
    public synchronized void remove(String key) {
        entries.remove(key);
    }

    @Override
    public synchronized Optional<Map<String, String>> take(String key) {
        var value = get(key);
        entries.remove(key);
        return value;
    }
}
