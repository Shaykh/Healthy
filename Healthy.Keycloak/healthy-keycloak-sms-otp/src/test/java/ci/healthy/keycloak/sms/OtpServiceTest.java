package ci.healthy.keycloak.sms;

import static org.assertj.core.api.Assertions.assertThat;

import ci.healthy.keycloak.sms.OtpService.Expired;
import ci.healthy.keycloak.sms.OtpService.RateLimited;
import ci.healthy.keycloak.sms.OtpService.Sent;
import ci.healthy.keycloak.sms.OtpService.TooManyAttempts;
import ci.healthy.keycloak.sms.OtpService.Valid;
import ci.healthy.keycloak.sms.OtpService.Wrong;
import java.security.SecureRandom;
import java.time.Duration;
import java.time.Instant;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;

class OtpServiceTest {

    private static final String PHONE = "+2250700000001";
    private static final Instant START = Instant.parse("2026-12-07T10:00:00Z");

    private MutableClock clock;
    private RecordingSmsSender sender;
    private OtpService service;

    @BeforeEach
    void setUp() {
        clock = new MutableClock(START);
        sender = new RecordingSmsSender();
        service = new OtpService(OtpPolicy.defaults(), new InMemoryOtpStateStore(clock), sender, clock,
                new SecureRandomCodeGenerator(new SecureRandom(), 6));
    }

    @Test
    void Given_GeneratedCode_When_Requested_Then_HasSixDigits() {
        var generator = new SecureRandomCodeGenerator(new SecureRandom(), 6);
        for (int i = 0; i < 200; i++) {
            assertThat(generator.get()).matches("\\d{6}");
        }
    }

    @Test
    void Given_NewNumber_When_CodeRequested_Then_SmsSentToThatNumberWithSixDigitCode() {
        var result = service.requestCode(PHONE);

        assertThat(result).isInstanceOf(Sent.class);
        assertThat(sender.phones).containsExactly(PHONE);
        assertThat(sender.lastCode()).matches("\\d{6}");
    }

    @Test
    void Given_SentCode_When_VerifiedWithinFiveMinutes_Then_Valid() {
        service.requestCode(PHONE);
        clock.advance(Duration.ofMinutes(4).plusSeconds(59));

        assertThat(service.verify(PHONE, sender.lastCode())).isInstanceOf(Valid.class);
    }

    @Test
    void Given_ValidatedCode_When_VerifiedAgain_Then_Expired() {
        service.requestCode(PHONE);
        var code = sender.lastCode();
        service.verify(PHONE, code);

        assertThat(service.verify(PHONE, code)).isInstanceOf(Expired.class);
    }

    @Test
    void Given_SentCode_When_VerifiedAfterFiveMinutes_Then_Expired() {
        service.requestCode(PHONE);
        clock.advance(Duration.ofMinutes(5));

        assertThat(service.verify(PHONE, sender.lastCode())).isInstanceOf(Expired.class);
    }

    @Test
    void Given_NoCodeRequested_When_Verified_Then_Expired() {
        assertThat(service.verify(PHONE, "123456")).isInstanceOf(Expired.class);
    }

    @Test
    void Given_WrongCodes_When_VerifiedThreeTimes_Then_NewCodeRequiredAndOldCodeRefused() {
        service.requestCode(PHONE);
        var good = sender.lastCode();
        var bad = good.equals("000000") ? "111111" : "000000";

        assertThat(service.verify(PHONE, bad)).isEqualTo(new Wrong(2));
        assertThat(service.verify(PHONE, bad)).isEqualTo(new Wrong(1));
        assertThat(service.verify(PHONE, bad)).isInstanceOf(TooManyAttempts.class);
        // Le bon code n'est plus accepté : un nouveau code est exigé.
        assertThat(service.verify(PHONE, good)).isInstanceOf(Expired.class);
    }

    @Test
    void Given_ExhaustedAttempts_When_NewCodeRequested_Then_AttemptsRestart() {
        service.requestCode(PHONE);
        var bad = sender.lastCode().equals("000000") ? "111111" : "000000";
        service.verify(PHONE, bad);
        service.verify(PHONE, bad);
        service.verify(PHONE, bad);

        service.requestCode(PHONE);

        assertThat(service.verify(PHONE, sender.lastCode())).isInstanceOf(Valid.class);
    }

    @Test
    void Given_FiveSendsInTheHour_When_SixthRequested_Then_RefusedWithRetryTimeOneHourLater() {
        for (int i = 0; i < 5; i++) {
            assertThat(service.requestCode(PHONE)).isInstanceOf(Sent.class);
            clock.advance(Duration.ofMinutes(1));
        }

        var result = service.requestCode(PHONE);

        assertThat(result).isEqualTo(new RateLimited(clock.instant().plus(Duration.ofHours(1))));
        assertThat(sender.messages).hasSize(5);
    }

    @Test
    void Given_BlockedNumber_When_RequestedAgainDuringBlock_Then_SameRetryTimeAndNoSms() {
        for (int i = 0; i < 5; i++) {
            service.requestCode(PHONE);
        }
        var first = (RateLimited) service.requestCode(PHONE);
        clock.advance(Duration.ofMinutes(30));

        var second = service.requestCode(PHONE);

        assertThat(second).isEqualTo(first);
        assertThat(sender.messages).hasSize(5);
    }

    @Test
    void Given_BlockedNumber_When_BlockElapsed_Then_SendsAgain() {
        for (int i = 0; i < 5; i++) {
            service.requestCode(PHONE);
        }
        var blocked = (RateLimited) service.requestCode(PHONE);
        clock.advance(Duration.between(clock.instant(), blocked.retryAt()));

        assertThat(service.requestCode(PHONE)).isInstanceOf(Sent.class);
    }

    @Test
    void Given_FiveSendsThenWindowElapsed_When_Requested_Then_CounterRestarts() {
        for (int i = 0; i < 5; i++) {
            service.requestCode(PHONE);
        }
        clock.advance(Duration.ofHours(1));

        assertThat(service.requestCode(PHONE)).isInstanceOf(Sent.class);
    }

    @Test
    void Given_OtherNumber_When_FirstNumberBlocked_Then_OtherNumberStillServed() {
        for (int i = 0; i < 6; i++) {
            service.requestCode(PHONE);
        }

        assertThat(service.requestCode("+2250700000002")).isInstanceOf(Sent.class);
    }
}
