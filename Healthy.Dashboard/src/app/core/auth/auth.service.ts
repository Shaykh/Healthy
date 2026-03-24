import { Injectable, signal } from '@angular/core';
import Keycloak from 'keycloak-js';

import { environment } from '../../../environments/environment';

/**
 * Keycloak OIDC (Authorization Code + PKCE) via keycloak-js.
 * When `environment.keycloak.enabled` is false, APIs are called without Bearer (dev without IdP).
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private keycloak?: Keycloak;

  /** Dev-only manual Bearer when Keycloak is disabled. */
  private readonly devTokenOverride = signal<string | null>(null);

  readonly initError = signal<string | null>(null);
  readonly authenticated = signal(false);
  readonly preferredUsername = signal<string | null>(null);
  readonly realmRoles = signal<string[]>([]);

  async initKeycloak(): Promise<void> {
    this.initError.set(null);
    if (!this.isKeycloakEnabled()) {
      this.authenticated.set(false);
      return;
    }

    const kc = environment.keycloak;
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
    }
  }

  private syncProfileFromToken(): void {
    const parsed = this.keycloak?.tokenParsed as Record<string, unknown> | undefined;
    const name = (parsed?.['preferred_username'] as string | undefined) ?? null;
    this.preferredUsername.set(name);
    const realmAccess = parsed?.['realm_access'] as { roles?: string[] } | undefined;
    this.realmRoles.set(realmAccess?.roles ?? []);
  }

  /** True when Keycloak should be used (enabled + url configured). */
  isKeycloakEnabled(): boolean {
    const kc = environment.keycloak;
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

  hasRealmRole(role: string): boolean {
    return this.realmRoles().includes(role);
  }
}
