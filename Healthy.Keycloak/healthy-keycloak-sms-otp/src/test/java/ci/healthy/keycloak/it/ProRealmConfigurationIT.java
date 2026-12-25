package ci.healthy.keycloak.it;

import static org.assertj.core.api.Assertions.assertThat;

import org.junit.jupiter.api.Test;
import org.keycloak.representations.idm.RealmRepresentation;

/** Réglages des realms importés pour les clés d'accès, la réinitialisation et le thème (D15, D16) ; CT-16-030. */
class ProRealmConfigurationIT {

    private static RealmRepresentation realm(String name) {
        return KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm(name).toRepresentation();
    }

    @Test
    void Given_TheProfessionalsRealm_When_Imported_Then_PasskeysRequireUserVerificationAndADiscoverableKey() {
        var realm = realm("professionals");

        assertThat(realm.getWebAuthnPolicyPasswordlessPasskeysEnabled()).isTrue();
        assertThat(realm.getWebAuthnPolicyPasswordlessUserVerificationRequirement()).isEqualTo("required");
        assertThat(realm.getWebAuthnPolicyPasswordlessRequireResidentKey()).isEqualTo("Yes");
        assertThat(realm.getWebAuthnPolicyPasswordlessResidentKey()).isEqualTo("required");
        assertThat(realm.getWebAuthnPolicyPasswordlessRpId()).isEqualTo("localhost");
        assertThat(realm.getWebAuthnPolicyPasswordlessRpEntityName()).isEqualTo("Seneya Pro");
        assertThat(realm.getWebAuthnPolicyPasswordlessExtraOrigins()).isNullOrEmpty();
        assertThat(realm.getLoginTheme()).isEqualTo("seneya-pro");
        assertThat(realm.getResetCredentialsFlow()).isEqualTo("pro-reset-credentials");
    }

    @Test
    void Given_TheProfessionalsRealm_When_Imported_Then_TheSessionStaysTwelveHoursAndPasskeyRegistrationIsAvailable() {
        var realm = realm("professionals");

        assertThat(realm.getSsoSessionMaxLifespan()).isEqualTo(43200);
        assertThat(realm.getSsoSessionIdleTimeout()).isEqualTo(43200);
        var actions = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals").flows().getRequiredActions();
        assertThat(actions).filteredOn(a -> a.getAlias().equals("webauthn-register-passwordless"))
                .singleElement().satisfies(a -> {
                    assertThat(a.isEnabled()).isTrue();
                    // Jamais imposée à tout compte : elle est proposée par le flux, annulable.
                    assertThat(a.isDefaultAction()).isFalse();
                });
    }

    @Test
    void Given_TheProfessionalsRealm_When_Imported_Then_TheStaffLogoutMarkerIsDeclaredAndAdminOnly() {
        var profile = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals").users().userProfile().getConfiguration();

        var attribute = profile.getAttribute("mfa_logout_pending");

        assertThat(attribute).as("declared, otherwise Keycloak drops it and a failed logout is never replayed").isNotNull();
        assertThat(attribute.getPermissions().getEdit()).containsExactly("admin");
        assertThat(attribute.getPermissions().getView()).containsExactly("admin");
    }

    @Test
    void Given_TheProfessionalsRealm_When_Imported_Then_AdminEventsAreKeptFiveYearsWithoutContentAndSignInEventsStayOff() {
        var config = KeycloakFixture.KEYCLOAK.getKeycloakAdminClient().realm("professionals").getRealmEventsConfig();

        assertThat(config.isAdminEventsEnabled()).isTrue();
        assertThat(config.isAdminEventsDetailsEnabled()).isFalse();
        assertThat(config.isEventsEnabled()).isFalse();
        // En secondes : 1826 jours (cinq ans, jour bissextile compris).
        assertThat(realm("professionals").getAttributes()).containsEntry("adminEventsExpiration", "157766400");
    }

    @Test
    void Given_ThePatientsRealm_When_Imported_Then_ItIsUnchanged() {
        var realm = realm("patients");

        assertThat(realm.getLoginTheme()).isEqualTo("seneya");
        assertThat(realm.getWebAuthnPolicyPasswordlessPasskeysEnabled()).isNotEqualTo(Boolean.TRUE);
        assertThat(realm.getResetCredentialsFlow()).isEqualTo("reset credentials");
        assertThat(realm.isAdminEventsEnabled()).isNotEqualTo(Boolean.TRUE);
    }
}
