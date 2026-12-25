package ci.healthy.keycloak.sms;

import static org.assertj.core.api.Assertions.assertThat;

import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Test;
import org.keycloak.Config;

/** Lecture des plafonds d'envoi dans la configuration du fournisseur : valeurs de RG-002 par défaut, réglage explicite sinon. */
class SmsOtpAuthenticatorFactoryTest {

    private static final String PREFIX = "sms-otp-factory-test.";

    private final Config.Scope scope = new Config.SystemPropertiesScope(PREFIX);

    @AfterEach
    void clear() {
        System.getProperties().keySet().removeIf(key -> key.toString().startsWith(PREFIX));
    }

    @Test
    void Given_NoConfiguration_When_PolicyRead_Then_DefaultCeilingsApply() {
        var policy = SmsOtpAuthenticatorFactory.policyFrom(scope);

        assertThat(policy).isEqualTo(OtpPolicy.defaults());
        assertThat(policy.maxSendsPerWindow()).isEqualTo(5);
    }

    @Test
    void Given_PerNumberCeiling_When_PolicyRead_Then_OnlyThatCeilingChanges() {
        System.setProperty(PREFIX + "max-sends-per-number", "50");

        var policy = SmsOtpAuthenticatorFactory.policyFrom(scope);

        assertThat(policy).isEqualTo(OtpPolicy.defaults().withSendCeilings(50, 20, 1000));
        assertThat(policy.maxSendsPerWindow()).isEqualTo(50);
    }
}
