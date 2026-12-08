package ci.healthy.keycloak.sms;

import java.time.Instant;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.Deque;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;

/**
 * Boîte aux lettres en mémoire du simulateur : les derniers messages par numéro. Propre à chaque nœud Keycloak ; réservée
 * au développement, à la CI et à la recette (D4).
 */
public final class SimulatorMessageBox {

    /** Nombre de messages gardés par numéro. */
    public static final int MAX_MESSAGES_PER_PHONE = 20;

    /** Message conservé par le simulateur. */
    public record SimulatedMessage(String phone, String message, Instant sentAt) {
    }

    private static final SimulatorMessageBox SHARED = new SimulatorMessageBox();

    private final Map<String, Deque<SimulatedMessage>> messages = new ConcurrentHashMap<>();

    /** Instance partagée entre le simulateur d'envoi et la ressource de lecture. */
    public static SimulatorMessageBox shared() {
        return SHARED;
    }

    /** Ajoute un message ; le plus ancien du numéro est écarté au-delà de {@link #MAX_MESSAGES_PER_PHONE}. */
    public void add(String phone, String message, Instant sentAt) {
        var queue = messages.computeIfAbsent(phone, key -> new ArrayDeque<>());
        synchronized (queue) {
            queue.addLast(new SimulatedMessage(phone, message, sentAt));
            while (queue.size() > MAX_MESSAGES_PER_PHONE) {
                queue.removeFirst();
            }
        }
    }

    /** Derniers messages d'un numéro, du plus ancien au plus récent. */
    public List<SimulatedMessage> messagesFor(String phone) {
        var queue = messages.get(phone);
        if (queue == null) {
            return List.of();
        }
        synchronized (queue) {
            return new ArrayList<>(queue);
        }
    }

    /** Vide la boîte (tests). */
    public void clear() {
        messages.clear();
    }
}
