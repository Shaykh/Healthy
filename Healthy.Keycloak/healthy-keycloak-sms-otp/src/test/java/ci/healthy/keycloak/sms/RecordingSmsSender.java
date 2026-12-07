package ci.healthy.keycloak.sms;

import java.util.ArrayList;
import java.util.List;
import java.util.regex.Pattern;

/** Port SMS de test : mémorise les messages et en extrait le code. */
final class RecordingSmsSender implements SmsSender {

    private static final Pattern CODE = Pattern.compile("\\b(\\d{6})\\b");

    final List<String> phones = new ArrayList<>();
    final List<String> messages = new ArrayList<>();

    @Override
    public void send(String phone, String message) {
        phones.add(phone);
        messages.add(message);
    }

    String lastCode() {
        var matcher = CODE.matcher(messages.get(messages.size() - 1));
        if (!matcher.find()) {
            throw new IllegalStateException("No six-digit code in the last message");
        }
        return matcher.group(1);
    }
}
