package ci.healthy.keycloak.sms;

import java.time.Clock;

/**
 * Simulateur d'agrégateur SMS (D4) : garde les messages en mémoire pour que les tests, l'E2E et la recette lisent le code
 * par la ressource de realm de développement. Il n'écrit jamais le message dans un journal.
 */
public final class SimulatorSmsSender implements SmsSenderProvider {

    private final SimulatorMessageBox box;
    private final Clock clock;

    public SimulatorSmsSender(SimulatorMessageBox box, Clock clock) {
        this.box = box;
        this.clock = clock;
    }

    @Override
    public void send(String phone, String message) {
        box.add(phone, message, clock.instant());
    }
}
