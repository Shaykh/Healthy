import { inject, Injectable, signal } from '@angular/core';
import Keycloak from 'keycloak-js';


import { AUTH_CONFIG, AUTH_POLICY_ROLES } from './auth.config';

/**
 * Keycloak OIDC (Authorization Code + PKCE) via keycloak-js.
 * When `AUTH_CONFIG.enabled` is false, APIs are called without Bearer (dev without IdP).
 *
 * Effective roles merge realm and client roles from the access token, matching
 * Healthy.Shared.Infrastructure.Authorization.KeycloakRoleClaimsTransformation.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly config = inject(AUTH_CONFIG);
  private readonly policyRoles = inject(AUTH_POLICY_ROLES, { optional: true });
  private keycloak?: Keycloak;

  /** Dev-only manual Bearer when Keycloak is disabled. */
  private readonly devTokenOverride = signal<string | null>(null);

  readonly initError = signal<string | null>(null);
  readonly authenticated = signal(false);
  readonly preferredUsername = signal<string | null>(null);
  /** Realm + client (`resource_access[clientId].roles`) roles from the JWT. */
  readonly effectiveRoles = signal<string[]>([]);

  async initKeycloak(): Promise<void> {
    this.initError.set(null);
    if (!this.isKeycloakEnabled()) {
      this.authenticated.set(false);
      return;
    }

    const kc = this.config;
    this.keycloak = new Keycloak({
      url: kc.url,
      realm: kc.realm,
      clientId: kc.clientId,
    });

    try {
      const ok = await this.keycloak.init({
        onLoad: 'check-sso',
        pkceMethod: 'S256',
        checkLoginIframe: false,
      });
      this.authenticated.set(!!ok);
      this.syncProfileFromToken();
      this.keycloak.onTokenExpired = () => {
        void this.keycloak?.updateToken(60).then((refreshed) => {
          if (refreshed) {
            this.syncProfileFromToken();
          }
        });
      };
    } catch (e: unknown) {
      const msg = e instanceof Error ? e.message : String(e);
      this.initError.set(msg);
      this.authenticated.set(false);
      this.preferredUsername.set(null);
      this.effectiveRoles.set([]);
    }
  }

  private syncProfileFromToken(): void {
    const parsed = this.keycloak?.tokenParsed as Record<string, unknown> | undefined;
    const name = (parsed?.['preferred_username'] as string | undefined) ?? null;
    this.preferredUsername.set(name);

    const merged = new Set<string>();
    const realmAccess = parsed?.['realm_access'] as { roles?: string[] } | undefined;
    for (const r of realmAccess?.roles ?? []) {
      if (r) merged.add(r);
    }
    const resourceAccess = parsed?.['resource_access'] as
      | Record<string, { roles?: string[] }>
      | undefined;
    const clientId = this.config.clientId;
    for (const r of resourceAccess?.[clientId]?.roles ?? []) {
      if (r) merged.add(r);
    }
    this.effectiveRoles.set([...merged]);
  }

  /** True when Keycloak should be used (enabled + url configured). */
  isKeycloakEnabled(): boolean {
    const kc = this.config;
    return !!kc?.enabled && !!kc.url?.trim();
  }

  /**
   * For route guards: when Keycloak is off, allow access without login.
   * When Keycloak is on, require a session (see authGuard).
   */
  isLoggedIn(): boolean {
    if (!this.isKeycloakEnabled()) {
      return true;
    }
    return this.authenticated();
  }

  getAccessToken(): string | null {
    if (!this.isKeycloakEnabled()) {
      return this.devTokenOverride();
    }
    return this.keycloak?.token ?? null;
  }

  /** Dev only when Keycloak is disabled — manual Bearer for testing. */
  setDevAccessToken(token: string | null): void {
    if (this.isKeycloakEnabled()) {
      return;
    }
    this.devTokenOverride.set(token);
  }

  /** Redirect to Keycloak login; returns to the app root by default. */
  login(): void {
    this.keycloak?.login({
      redirectUri: window.location.origin + '/',
    });
  }

  logout(): void {
    this.keycloak?.logout({
      redirectUri: window.location.origin + '/',
    });
  }

  /** Case-insensitive match against effective JWT roles (realm + client). */
  hasRole(role: string): boolean {
    const want = role.toLowerCase();
    return this.effectiveRoles().some((r) => r.toLowerCase() === want);
  }

  /**
   * True if the user has at least one role required by the backend policy
   * (same OR semantics as ASP.NET RequireRole).
   */
  satisfiesPolicy(policy: string): boolean {
    if (!this.isKeycloakEnabled()) {
      return true;
    }
    const required = this.policyRoles?.[policy] ?? [];
    return required.some((r) => this.hasRole(r));
  }
}
