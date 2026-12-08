package ci.healthy.keycloak.sms;

import static org.assertj.core.api.Assertions.assertThat;

import java.security.SecureRandom;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import java.util.logging.Handler;
import java.util.logging.Level;
import java.util.logging.LogRecord;
import java.util.logging.Logger;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;

/** Guide A.11 et D4 : aucun code, ni le numéro en clair, dans un journal, simulateur compris. */
class NoOtpInLogsTest {

    private final List<String> lines = new ArrayList<>();
    private final Logger root = Logger.getLogger("");
    private Handler handler;
    private Level previousLevel;

    @BeforeEach
    void captureLogs() {
        previousLevel = root.getLevel();
        root.setLevel(Level.ALL);
        handler = new Handler() {
            @Override
            public void publish(LogRecord record) {
                var text = new java.util.logging.SimpleFormatter().formatMessage(record);
                lines.add(record.getLoggerName() + " " + text);
            }

            @Override
            public void flush() {
            }

            @Override
            public void close() {
            }
        };
        handler.setLevel(Level.ALL);
        root.addHandler(handler);
    }

    @AfterEach
    void releaseLogs() {
        root.removeHandler(handler);
        root.setLevel(previousLevel);
    }

    @Test
    void Given_FullOtpCycle_When_SentVerifiedAndBlocked_Then_NoCodeNorPhoneInAnyLog() {
        var clock = new MutableClock(Instant.parse("2026-12-07T10:00:00Z"));
        var box = new SimulatorMessageBox();
        var sender = new SimulatorSmsSender(box, clock);
        var service = new OtpService(OtpPolicy.defaults(), new InMemoryOtpStateStore(clock), sender, clock,
                new SecureRandomCodeGenerator(new SecureRandom(), 6));
        var phone = "+2250700000001";

        service.requestCode(phone);
        var message = box.messagesFor(phone).get(0).message();
        var code = message.replaceAll("\\D*(\\d{6})\\D*", "$1");
        service.verify(phone, "000000");
        service.verify(phone, "000000");
        service.verify(phone, "000000");
        service.verify(phone, code);
        for (int i = 0; i < 6; i++) {
            service.requestCode(phone);
        }

        assertThat(lines).isNotEmpty();
        assertThat(String.join("\n", lines)).doesNotContain(code).doesNotContain("0700000001");
    }
}
