package ci.healthy.keycloak.sms;

import jakarta.ws.rs.GET;
import jakarta.ws.rs.Path;
import jakarta.ws.rs.Produces;
import jakarta.ws.rs.QueryParam;
import jakarta.ws.rs.core.MediaType;
import jakarta.ws.rs.core.Response;
import java.io.IOException;
import java.util.List;
import java.util.Map;
import org.keycloak.util.JsonSerialization;

/**
 * Ressource de realm de développement : {@code GET /realms/{realm}/sms-simulator/messages?phone=...} renvoie les derniers
 * messages du simulateur (D4). Sans simulateur actif, elle répond 404 : elle n'expose rien.
 */
public final class SmsSimulatorResource {

    private final boolean simulatorActive;
    private final SimulatorMessageBox box;

    public SmsSimulatorResource(boolean simulatorActive, SimulatorMessageBox box) {
        this.simulatorActive = simulatorActive;
        this.box = box;
    }

    @GET
    @Path("messages")
    @Produces(MediaType.APPLICATION_JSON)
    public Response messages(@QueryParam("phone") String phone) throws IOException {
        if (!simulatorActive || phone == null || phone.isBlank()) {
            return Response.status(Response.Status.NOT_FOUND).build();
        }
        // Un « + » non encodé dans l'URL arrive comme une espace.
        var key = phone.startsWith(" ") ? "+" + phone.trim() : phone.trim();
        List<Map<String, String>> body = box.messagesFor(key).stream()
                .map(m -> Map.of("phone", m.phone(), "message", m.message(), "sentAt", m.sentAt().toString()))
                .toList();
        return Response.ok(JsonSerialization.writeValueAsString(body), MediaType.APPLICATION_JSON).build();
    }
}
