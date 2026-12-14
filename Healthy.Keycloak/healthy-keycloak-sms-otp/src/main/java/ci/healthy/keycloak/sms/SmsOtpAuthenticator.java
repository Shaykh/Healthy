package ci.healthy.keycloak.sms;

import jakarta.ws.rs.core.MultivaluedMap;
import jakarta.ws.rs.core.Response;
import java.security.SecureRandom;
import java.time.Clock;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import org.jboss.logging.Logger;
import org.keycloak.authentication.AuthenticationFlowContext;
import org.keycloak.authentication.AuthenticationFlowError;
import org.keycloak.authentication.Authenticator;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.RealmModel;
import org.keycloak.models.UserModel;

/**
 * Authenticator OTP SMS du realm {@code patients} (D3) : saisie du numéro (RG-001), envoi du code, saisie du code (RG-002).
 * Le compte est créé <strong>après</strong> la vérification du code ; un numéro déjà inscrit est simplement connecté.
 */
public final class SmsOtpAuthenticator implements Authenticator {

    static final String NOTE_PHONE = "healthy.sms.phone";
    static final String PATIENT_ROLE = "patient";
    static final String PHONE_ATTRIBUTE = "phone_number";

    private static final Logger LOG = Logger.getLogger(SmsOtpAuthenticator.class);
    private static final String FORM_PHONE = "sms-phone.ftl";
    private static final String FORM_CODE = "sms-code.ftl";
    private static final DateTimeFormatter RETRY_TIME = DateTimeFormatter.ofPattern("HH:mm 'UTC' 'le' dd/MM/yyyy");

    private final SecureRandom random = new SecureRandom();
    private final OtpPolicy policy;
    private final ClientAddressResolver addressResolver;

    /** Authenticator avec les plafonds par défaut et sans proxy de confiance (l'en-tête {@code X-Forwarded-For} est ignoré). */
    public SmsOtpAuthenticator() {
        this(OtpPolicy.defaults(), ClientAddressResolver.parse(""));
    }

    /**
     * @param policy          règles du code et plafonds d'envoi (REV-11-011)
     * @param addressResolver résolution de l'adresse IP du client, avec les proxys de confiance
     */
    public SmsOtpAuthenticator(OtpPolicy policy, ClientAddressResolver addressResolver) {
        this.policy = policy;
        this.addressResolver = addressResolver;
    }

    @Override
    public void authenticate(AuthenticationFlowContext context) {
        context.getAuthenticationSession().removeAuthNote(NOTE_PHONE);
        context.challenge(context.form().createForm(FORM_PHONE));
    }

    @Override
    public void action(AuthenticationFlowContext context) {
        MultivaluedMap<String, String> form = context.getHttpRequest().getDecodedFormParameters();
        var phone = context.getAuthenticationSession().getAuthNote(NOTE_PHONE);

        if (phone == null || form.containsKey("change")) {
            handlePhoneStep(context, form.getFirst("phone"));
        } else if (form.containsKey("resend")) {
            sendCode(context, phone);
        } else {
            handleCodeStep(context, phone, form.getFirst("code"));
        }
    }

    private void handlePhoneStep(AuthenticationFlowContext context, String rawPhone) {
        var phone = PhoneNumber.normalize(rawPhone);
        if (phone.isEmpty()) {
            context.getAuthenticationSession().removeAuthNote(NOTE_PHONE);
            context.challenge(context.form().setAttribute("phone", rawPhone == null ? "" : rawPhone)
                    .setError("smsInvalidPhone").createForm(FORM_PHONE));
            return;
        }
        sendCode(context, phone.get());
    }

    private void sendCode(AuthenticationFlowContext context, String phone) {
        var result = service(context).requestCode(phone, clientAddress(context));
        if (result instanceof OtpService.RateLimited limited) {
            // Le numéro reste mémorisé : l'utilisateur peut en saisir un autre.
            context.getAuthenticationSession().removeAuthNote(NOTE_PHONE);
            var retryAt = RETRY_TIME.format(limited.retryAt().atZone(ZoneOffset.UTC));
            context.challenge(context.form().setAttribute("phone", phone)
                    .setError("smsRateLimited", retryAt).createForm(FORM_PHONE));
            return;
        }
        context.getAuthenticationSession().setAuthNote(NOTE_PHONE, phone);
        context.challenge(context.form().setAttribute("phone", phone).createForm(FORM_CODE));
    }

    private void handleCodeStep(AuthenticationFlowContext context, String phone, String code) {
        var result = service(context).verify(phone, code);
        if (result instanceof OtpService.Valid) {
            var user = findOrCreateUser(context, phone);
            if (!user.isEnabled()) {
                context.getEvent().user(user);
                context.failure(AuthenticationFlowError.USER_DISABLED);
                return;
            }
            context.getAuthenticationSession().removeAuthNote(NOTE_PHONE);
            context.setUser(user);
            context.success();
            return;
        }

        Response challenge;
        if (result instanceof OtpService.Wrong wrong) {
            challenge = context.form().setAttribute("phone", phone)
                    .setError("smsWrongCode", wrong.remainingAttempts()).createForm(FORM_CODE);
        } else if (result instanceof OtpService.TooManyAttempts) {
            challenge = context.form().setAttribute("phone", phone).setError("smsTooManyAttempts").createForm(FORM_CODE);
        } else {
            challenge = context.form().setAttribute("phone", phone).setError("smsCodeExpired").createForm(FORM_CODE);
        }
        context.challenge(challenge);
    }

    private UserModel findOrCreateUser(AuthenticationFlowContext context, String phone) {
        KeycloakSession session = context.getSession();
        RealmModel realm = context.getRealm();
        var existing = session.users().getUserByUsername(realm, phone);
        if (existing != null) {
            return existing;
        }
        var user = session.users().addUser(realm, phone);
        user.setEnabled(true);
        user.setSingleAttribute(PHONE_ATTRIBUTE, phone);
        var role = realm.getRole(PATIENT_ROLE);
        if (role != null) {
            user.grantRole(role);
        }
        LOG.infof("Patient account created for %s", PhoneNumber.mask(phone));
        return user;
    }

    private OtpService service(AuthenticationFlowContext context) {
        var session = context.getSession();
        var sender = session.getProvider(SmsSenderProvider.class);
        if (sender == null) {
            throw new IllegalStateException("No sms-sender provider is configured (spi-sms-sender-provider)");
        }
        return new OtpService(policy, new KeycloakOtpStateStore(session.singleUseObjects()), sender, Clock.systemUTC(),
                new SecureRandomCodeGenerator(random, policy.codeLength()));
    }

    private String clientAddress(AuthenticationFlowContext context) {
        var forwarded = context.getHttpRequest().getHttpHeaders().getRequestHeader("X-Forwarded-For");
        return addressResolver.resolve(context.getConnection().getRemoteAddr(), forwarded);
    }

    @Override
    public boolean requiresUser() {
        return false;
    }

    @Override
    public boolean configuredFor(KeycloakSession session, RealmModel realm, UserModel user) {
        return true;
    }

    @Override
    public void setRequiredActions(KeycloakSession session, RealmModel realm, UserModel user) {
    }

    @Override
    public void close() {
    }
}
