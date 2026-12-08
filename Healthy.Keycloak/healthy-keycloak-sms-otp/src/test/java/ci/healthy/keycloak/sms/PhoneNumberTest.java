package ci.healthy.keycloak.sms;

import static org.assertj.core.api.Assertions.assertThat;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;

class PhoneNumberTest {

    @ParameterizedTest
    @ValueSource(strings = {"+2250700000001", "+225 07 00 00 00 01", "  +225-07.00.00.00.01 ", "002250700000001", "+225 0700000001"})
    void Given_ValidIvorianNumber_When_Normalized_Then_ReturnsE164(String raw) {
        assertThat(PhoneNumber.normalize(raw)).contains("+2250700000001");
    }

    @ParameterizedTest
    @ValueSource(strings = {"", "   ", "0700000001", "+22507000", "+225070000000012", "+3360612345678", "+225abcdefghij", "+225 07 00 00 00 0x"})
    void Given_InvalidNumber_When_Normalized_Then_ReturnsEmpty(String raw) {
        assertThat(PhoneNumber.normalize(raw)).isEmpty();
    }

    @Test
    void Given_Null_When_Normalized_Then_ReturnsEmpty() {
        assertThat(PhoneNumber.normalize(null)).isEmpty();
    }

    @Test
    void Given_Number_When_Masked_Then_KeepsOnlyLastTwoDigits() {
        assertThat(PhoneNumber.mask("+2250700000001")).isEqualTo("+225********01").doesNotContain("0700000001");
    }
}
