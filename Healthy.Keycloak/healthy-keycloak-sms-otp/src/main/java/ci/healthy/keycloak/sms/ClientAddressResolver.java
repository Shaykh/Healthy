package ci.healthy.keycloak.sms;

import java.net.InetAddress;
import java.net.UnknownHostException;
import java.util.ArrayList;
import java.util.List;
import java.util.regex.Pattern;

/**
 * Détermine l'adresse IP du client pour le plafond par adresse (REV-11-011). L'en-tête {@code X-Forwarded-For} n'est lu que
 * si l'adresse du pair TCP est celle d'un <strong>proxy de confiance</strong> (liste d'adresses ou de blocs CIDR) : sinon un
 * client forgerait l'en-tête pour contourner le plafond. Sans proxy de confiance configuré, l'en-tête est toujours ignoré.
 * Dans une chaîne, la première entrée non fiable en partant de la droite est retenue (les entrées de gauche sont forgeables).
 */
public final class ClientAddressResolver {

    private static final String HEADER_SEPARATOR = ",";
    private static final Pattern IPV4 = Pattern.compile("\\d{1,3}(\\.\\d{1,3}){3}");

    private record Network(byte[] address, int prefixLength) {
        boolean contains(byte[] candidate) {
            if (candidate.length != address.length) {
                return false;
            }
            int fullBytes = prefixLength / 8;
            for (int i = 0; i < fullBytes; i++) {
                if (candidate[i] != address[i]) {
                    return false;
                }
            }
            int rest = prefixLength % 8;
            if (rest == 0) {
                return true;
            }
            int mask = (0xFF << (8 - rest)) & 0xFF;
            return (candidate[fullBytes] & mask) == (address[fullBytes] & mask);
        }
    }

    private final List<Network> trusted;

    private ClientAddressResolver(List<Network> trusted) {
        this.trusted = trusted;
    }

    /** Construit le résolveur depuis une liste séparée par des virgules d'adresses ou de blocs CIDR (vide : aucun proxy de confiance). */
    public static ClientAddressResolver parse(String trustedProxies) {
        var networks = new ArrayList<Network>();
        if (trustedProxies != null) {
            for (var raw : trustedProxies.split(HEADER_SEPARATOR)) {
                var entry = raw.trim();
                if (entry.isEmpty()) {
                    continue;
                }
                var slash = entry.indexOf('/');
                var address = literal(slash < 0 ? entry : entry.substring(0, slash));
                if (address == null) {
                    throw new IllegalArgumentException("Invalid trusted proxy entry: " + entry);
                }
                int prefix = slash < 0 ? address.length * 8 : Integer.parseInt(entry.substring(slash + 1).trim());
                if (prefix < 0 || prefix > address.length * 8) {
                    throw new IllegalArgumentException("Invalid trusted proxy prefix: " + entry);
                }
                networks.add(new Network(address, prefix));
            }
        }
        return new ClientAddressResolver(List.copyOf(networks));
    }

    /** Résout l'adresse du client depuis l'adresse du pair et les valeurs de l'en-tête {@code X-Forwarded-For}. */
    public String resolve(String remoteAddress, List<String> forwardedFor) {
        if (remoteAddress == null || trusted.isEmpty() || !isTrusted(remoteAddress) || forwardedFor == null) {
            return remoteAddress;
        }
        var hops = new ArrayList<String>();
        for (var value : forwardedFor) {
            for (var part : value.split(HEADER_SEPARATOR)) {
                hops.add(part.trim());
            }
        }
        for (int i = hops.size() - 1; i >= 0; i--) {
            var hop = hops.get(i);
            if (literal(hop) == null) {
                // Entrée illisible : l'en-tête n'est pas fiable, le pair reste l'adresse retenue.
                return remoteAddress;
            }
            if (!isTrusted(hop)) {
                return hop;
            }
        }
        return remoteAddress;
    }

    private boolean isTrusted(String address) {
        var bytes = literal(address);
        return bytes != null && trusted.stream().anyMatch(network -> network.contains(bytes));
    }

    /** Octets d'une adresse IP littérale, {@code null} sinon (jamais de résolution DNS). */
    private static byte[] literal(String text) {
        if (text == null || !(IPV4.matcher(text).matches() || (text.contains(":") && text.matches("[0-9a-fA-F:.]+")))) {
            return null;
        }
        try {
            return InetAddress.getByName(text).getAddress();
        } catch (UnknownHostException e) {
            return null;
        }
    }
}
