package ci.healthy.keycloak.sms;

import static org.assertj.core.api.Assertions.assertThat;

import java.util.List;
import org.junit.jupiter.api.Test;

class ClientAddressResolverTest {

    private static final String PEER = "10.0.0.5";

    @Test
    void Given_NoTrustedProxy_When_ForwardedHeaderPresent_Then_HeaderIgnored() {
        var resolver = ClientAddressResolver.parse("");

        assertThat(resolver.resolve("198.51.100.9", List.of("203.0.113.7"))).isEqualTo("198.51.100.9");
    }

    @Test
    void Given_UntrustedPeer_When_ForwardedHeaderForged_Then_PeerAddressUsed() {
        var resolver = ClientAddressResolver.parse("10.0.0.0/8");

        assertThat(resolver.resolve("198.51.100.9", List.of("203.0.113.7"))).isEqualTo("198.51.100.9");
    }

    @Test
    void Given_TrustedPeer_When_ForwardedHeaderPresent_Then_ClientAddressUsed() {
        var resolver = ClientAddressResolver.parse("10.0.0.0/8");

        assertThat(resolver.resolve(PEER, List.of("203.0.113.7"))).isEqualTo("203.0.113.7");
    }

    @Test
    void Given_ChainWithTrustedHops_When_Resolved_Then_RightmostUntrustedEntryUsed() {
        var resolver = ClientAddressResolver.parse("10.0.0.5, 10.0.0.6");

        // Le client peut forger les entrées de gauche : seule la première entrée non fiable en partant de la droite compte.
        assertThat(resolver.resolve(PEER, List.of("1.2.3.4, 203.0.113.7, 10.0.0.6"))).isEqualTo("203.0.113.7");
    }

    @Test
    void Given_TrustedPeer_When_HeaderMissingOrMalformed_Then_PeerAddressUsed() {
        var resolver = ClientAddressResolver.parse("10.0.0.5");

        assertThat(resolver.resolve(PEER, List.of())).isEqualTo(PEER);
        assertThat(resolver.resolve(PEER, List.of("not-an-ip"))).isEqualTo(PEER);
    }

    @Test
    void Given_Ipv6TrustedProxy_When_Resolved_Then_Supported() {
        var resolver = ClientAddressResolver.parse("fd00::/8");

        assertThat(resolver.resolve("fd00::1", List.of("2001:db8::7"))).isEqualTo("2001:db8::7");
    }
}
