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
import java.util.ArrayList;
import java.util.Map;
import java.util.Optional;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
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

    /**
     * Magasin dont les lectures et retraits attendent que toutes les vérifications soient lancées (course forcée).
     * Le rendez-vous n'est actif qu'après {@link #arm()} : la préparation (émission du code) passe sans attendre.
     * Une barrière rompue ou expirée fait échouer le test (REV-11-013).
     */
    private static final class RendezVousStore implements OtpStateStore {
        private final OtpStateStore inner;
        private final CyclicBarrier barrier;
        private volatile boolean armed;

        RendezVousStore(OtpStateStore inner, int parties) {
            this.inner = inner;
            this.barrier = new CyclicBarrier(parties);
        }

        void arm() {
            armed = true;
        }

        private void rendezVous() {
            if (!armed) {
                return;
            }
            try {
                barrier.await(5, TimeUnit.SECONDS);
            } catch (Exception e) {
                throw new IllegalStateException("The rendezvous barrier was broken or timed out: the race is not forced", e);
            }
        }

        @Override
        public Optional<Map<String, String>> get(String key) {
            rendezVous();
            return inner.get(key);
        }

        @Override
        public void put(String key, Duration timeToLive, Map<String, String> value) {
            inner.put(key, timeToLive, value);
        }

        @Override
        public void remove(String key) {
            inner.remove(key);
        }

        @Override
        public Optional<Map<String, String>> take(String key) {
            rendezVous();
            return inner.take(key);
        }
    }

    @Test
    void Given_ConcurrentVerifications_When_AllWrong_Then_AtMostThreeAttemptsAreEvaluated() throws Exception {
        int parallel = 12;
        var store = new RendezVousStore(new InMemoryOtpStateStore(clock), parallel);
        var concurrent = new OtpService(OtpPolicy.defaults(), store, sender, clock, () -> "123456");
        concurrent.requestCode(PHONE);
        store.arm();
        var pool = Executors.newFixedThreadPool(parallel);
        try {
            var futures = new ArrayList<java.util.concurrent.Future<OtpService.VerifyResult>>();
            for (int i = 0; i < parallel; i++) {
                futures.add(pool.submit(() -> concurrent.verify(PHONE, "000000")));
            }
            long evaluated = 0;
            long expired = 0;
            for (var future : futures) {
                var result = future.get(10, TimeUnit.SECONDS);
                if (result instanceof Expired) {
                    expired++;
                } else {
                    assertThat(result).isInstanceOfAny(Wrong.class, TooManyAttempts.class);
                    evaluated++;
                }
            }

            assertThat(evaluated).isLessThanOrEqualTo(3);
            assertThat(expired).isEqualTo(parallel - evaluated);
        } finally {
            pool.shutdownNow();
        }
    }

    @Test
    void Given_OtherNumber_When_FirstNumberBlocked_Then_OtherNumberStillServed() {
        for (int i = 0; i < 6; i++) {
            service.requestCode(PHONE);
        }

        assertThat(service.requestCode("+2250700000002")).isInstanceOf(Sent.class);
    }

    @Test
    void Given_SameAddress_When_LimitReachedAcrossNumbers_Then_RefusedWithRetryTimeAndNoSms() {
        var limited = new OtpService(new OtpPolicy(6, Duration.ofMinutes(5), 3, 5, Duration.ofHours(1), Duration.ofHours(1), 3, 1000),
                new InMemoryOtpStateStore(clock), sender, clock, new SecureRandomCodeGenerator(new SecureRandom(), 6));
        for (int i = 0; i < 3; i++) {
            assertThat(limited.requestCode("+22507000001" + i + "0", "203.0.113.7")).isInstanceOf(Sent.class);
        }

        var result = limited.requestCode("+2250700000199", "203.0.113.7");

        assertThat(result).isEqualTo(new RateLimited(START.plus(Duration.ofHours(1))));
        assertThat(sender.phones).hasSize(3);
    }

    @Test
    void Given_AddressLimitReached_When_OtherAddressRequests_Then_Sent() {
        var limited = new OtpService(new OtpPolicy(6, Duration.ofMinutes(5), 3, 5, Duration.ofHours(1), Duration.ofHours(1), 1, 1000),
                new InMemoryOtpStateStore(clock), sender, clock, new SecureRandomCodeGenerator(new SecureRandom(), 6));
        limited.requestCode(PHONE, "203.0.113.7");

        assertThat(limited.requestCode("+2250700000002", "203.0.113.8")).isInstanceOf(Sent.class);
    }

    @Test
    void Given_AddressWindowElapsed_When_Requested_Then_CounterRestarts() {
        var limited = new OtpService(new OtpPolicy(6, Duration.ofMinutes(5), 3, 5, Duration.ofHours(1), Duration.ofHours(1), 1, 1000),
                new InMemoryOtpStateStore(clock), sender, clock, new SecureRandomCodeGenerator(new SecureRandom(), 6));
        limited.requestCode(PHONE, "203.0.113.7");
        clock.advance(Duration.ofHours(1));

        assertThat(limited.requestCode("+2250700000002", "203.0.113.7")).isInstanceOf(Sent.class);
    }

    @Test
    void Given_GlobalHourlyCeilingReached_When_AnyoneRequests_Then_RefusedUntilWindowEnds() {
        var limited = new OtpService(new OtpPolicy(6, Duration.ofMinutes(5), 3, 5, Duration.ofHours(1), Duration.ofHours(1), 100, 2),
                new InMemoryOtpStateStore(clock), sender, clock, new SecureRandomCodeGenerator(new SecureRandom(), 6));
        limited.requestCode(PHONE, "203.0.113.1");
        limited.requestCode("+2250700000002", "203.0.113.2");

        var result = limited.requestCode("+2250700000003", "203.0.113.3");

        assertThat(result).isEqualTo(new RateLimited(START.plus(Duration.ofHours(1))));
        assertThat(sender.phones).hasSize(2);
    }

    @Test
    void Given_RefusedForTheNumber_When_Requested_Then_GlobalCeilingIsNotConsumed() {
        var limited = new OtpService(new OtpPolicy(6, Duration.ofMinutes(5), 3, 1, Duration.ofHours(1), Duration.ofHours(1), 100, 2),
                new InMemoryOtpStateStore(clock), sender, clock, new SecureRandomCodeGenerator(new SecureRandom(), 6));
        limited.requestCode(PHONE, "203.0.113.1");
        limited.requestCode(PHONE, "203.0.113.1");
        limited.requestCode(PHONE, "203.0.113.1");

        assertThat(limited.requestCode("+2250700000002", "203.0.113.2")).isInstanceOf(Sent.class);
    }

    @Test
    void Given_NoAddress_When_Requested_Then_OnlyNumberAndGlobalLimitsApply() {
        var limited = new OtpService(new OtpPolicy(6, Duration.ofMinutes(5), 3, 5, Duration.ofHours(1), Duration.ofHours(1), 1, 1000),
                new InMemoryOtpStateStore(clock), sender, clock, new SecureRandomCodeGenerator(new SecureRandom(), 6));

        assertThat(limited.requestCode(PHONE, null)).isInstanceOf(Sent.class);
        assertThat(limited.requestCode("+2250700000002", null)).isInstanceOf(Sent.class);
    }

    @Test
    void Given_Defaults_When_Read_Then_TwentyPerAddressAndThousandGlobalPerHour() {
        var defaults = OtpPolicy.defaults();

        assertThat(defaults.maxSendsPerAddress()).isEqualTo(20);
        assertThat(defaults.maxSendsGlobal()).isEqualTo(1000);
    }
}
