package ci.healthy.keycloak.sms;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Instant;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;

class SimulatorSmsSenderTest {

    private static final Instant NOW = Instant.parse("2026-12-07T10:00:00Z");

    private SimulatorMessageBox box;
    private SimulatorSmsSender sender;

    @BeforeEach
    void setUp() {
        box = new SimulatorMessageBox();
        sender = new SimulatorSmsSender(box, new MutableClock(NOW));
    }

    @Test
    void Given_MessagesSent_When_ReadByPhone_Then_ReturnsThemOldestFirst() {
        sender.send("+2250700000001", "first 111111");
        sender.send("+2250700000001", "second 222222");
        sender.send("+2250700000002", "other 333333");

        assertThat(box.messagesFor("+2250700000001")).extracting(SimulatorMessageBox.SimulatedMessage::message)
                .containsExactly("first 111111", "second 222222");
        assertThat(box.messagesFor("+2250700000003")).isEmpty();
    }

    @Test
    void Given_MoreThanTheLimit_When_Sent_Then_OldestMessagesDropped() {
        for (int i = 0; i < SimulatorMessageBox.MAX_MESSAGES_PER_PHONE + 5; i++) {
            sender.send("+2250700000001", "message " + i);
        }

        var kept = box.messagesFor("+2250700000001");
        assertThat(kept).hasSize(SimulatorMessageBox.MAX_MESSAGES_PER_PHONE);
        assertThat(kept.get(0).message()).isEqualTo("message 5");
    }
}
