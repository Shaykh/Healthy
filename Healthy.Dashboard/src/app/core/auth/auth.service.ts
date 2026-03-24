import { Injectable, signal } from '@angular/core';

/**
 * Placeholder for OIDC / Keycloak integration (Authorization Code + PKCE).
 * Wire token acquisition here and expose access token for the HTTP interceptor.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  /** Replace with real token from Keycloak when auth is implemented. */
  private readonly accessToken = signal<string | null>(null);

  getAccessToken(): string | null {
    return this.accessToken();
  }

  /** Dev-only: simulate an authenticated admin session without Keycloak. */
  setDevAccessToken(token: string | null): void {
    this.accessToken.set(token);
  }

  isAuthenticated(): boolean {
    return this.accessToken() != null && this.accessToken()!.length > 0;
  }
}
