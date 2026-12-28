import { inject, Injectable, InjectionToken, signal } from '@angular/core';
import Keycloak from 'keycloak-js';


import { AUTH_CONFIG, AUTH_POLICY_ROLES, AuthConfig } from './auth.config';

/**
 * Effacements à faire quand la session se termine (déconnexion ou session fermée côté Keycloak) : ce que l'application a gardé
 * sur l'appareil ne doit pas survivre à l'utilisateur. Fournisseurs multiples.
 */
export const AUTH_SESSION_END = new InjectionToken<readonly (() => void)[]>('hy.auth.sessionEnd');

/** Appartenance de l'utilisateur à un établissement : identifiant et rôles dans cet établissement (claim `establishments`, D5). */
export interface EstablishmentMembership {
  id: string;
  roles: string[];
}

/**
 * Lit le claim `establishments` du jeton (forme `[{"id":"<uuid>","roles":["practitioner"]}]`, D5). Le mapper Keycloak de type JSON
 * renvoie un tableau ; une chaîne JSON est aussi acceptée. Toute valeur inexploitable donne une liste vide ; les entrées sans
 * identifiant sont ignorées, les doublons d'identifiant aussi (la première occurrence est conservée).
 */
export function parseEstablishmentsClaim(raw: unknown): EstablishmentMembership[] {
  let value = raw;
  if (typeof value === 'string') {
    try {
      value = JSON.parse(value) as unknown;
    } catch {
      return [];
    }
  }
  if (!Array.isArray(value)) {
    return [];
  }
  const memberships = new Map<string, EstablishmentMembership>();
  for (const entry of value as unknown[]) {
    const item = entry as { id?: unknown; roles?: unknown } | null;
    const id = typeof item?.id === 'string' ? item.id.trim() : '';
    if (!id || memberships.has(id)) {
      continue;
    }
    const roles = Array.isArray(item?.roles)
      ? (item.roles as unknown[]).filter((r): r is string => typeof r === 'string' && r !== '')
      : [];
    memberships.set(id, { id, roles });
  }
  return [...memberships.values()];
}

/**
 * Keycloak OIDC (Authorization Code + PKCE) via keycloak-js.
 * When `AUTH_CONFIG.enabled` is false, APIs are called without Bearer (dev without IdP).
 *
 * Effective roles merge realm and client roles from the access token, matching
 * Healthy.Shared.Infrastructure.Authorization.KeycloakRoleClaimsTransformation.
 */
/** Nom lu dans un claim : chaîne non vide une fois rognée, sinon `null`. */
function nameClaim(value: unknown): string | null {
  return typeof value === 'string' && value.trim() !== '' ? value.trim() : null;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly config = inject(AUTH_CONFIG);
  private readonly policyRoles = inject(AUTH_POLICY_ROLES, { optional: true });
  private readonly sessionEndHandlers = inject(AUTH_SESSION_END, { optional: true }) ?? [];
  private keycloak?: Keycloak;

  /** Dev-only manual Bearer when Keycloak is disabled. */
  private readonly devTokenOverride = signal<string | null>(null);

  readonly initError = signal<string | null>(null);
  readonly authenticated = signal(false);
  /**
   * Vrai quand Keycloak a refusé le renouvellement du jeton (session fermée ou expirée) : keycloak-js ne vide les jetons que sur
   * un refus (HTTP 400), jamais sur une coupure réseau. `authenticated` reste inchangé, la garde de connexion ne redirige donc pas
   * d'elle-même : chaque application choisit de le signaler (portail pro).
   */
  readonly sessionLost = signal(false);
  readonly preferredUsername = signal<string | null>(null);
  /** Realm + client (`resource_access[clientId].roles`) roles from the JWT. */
  readonly effectiveRoles = signal<string[]>([]);
  /** Établissements du claim `establishments` du jeton (realm `professionals`) ; vide sans session ou sans claim. */
  readonly establishments = signal<EstablishmentMembership[]>([]);
  /** Identifiant du profil professionnel (claim `professional_id`, D7) ; `null` tant que Staff ne l'a pas synchronisé. */
  readonly professionalId = signal<string | null>(null);
  /** Identifiant du patient (claim `patient_id`, D6 de l'itération 13) ; `null` tant que Patient ne l'a pas synchronisé. */
  readonly patientId = signal<string | null>(null);
  /** Prénom saisi à l'inscription (claim `given_name` de la portée `profile`), ou `null` ; repris par « Mon profil » (RCT-12-18). */
  readonly givenName = signal<string | null>(null);
  /** Nom saisi à l'inscription (claim `family_name`), ou `null`. */
  readonly familyName = signal<string | null>(null);

  async initKeycloak(): Promise<void> {
    this.initError.set(null);
    if (!this.isKeycloakEnabled()) {
      this.authenticated.set(false);
      return;
    }

    this.keycloak = this.createKeycloak(this.config);

    try {
      const ok = await this.keycloak.init({
        onLoad: 'check-sso',
        pkceMethod: 'S256',
        checkLoginIframe: false,
      });
      this.authenticated.set(!!ok);
      this.syncProfileFromToken();
      this.keycloak.onAuthLogout = () => {
        this.endSession();
        this.sessionLost.set(true);
      };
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
      this.establishments.set([]);
      this.professionalId.set(null);
      this.patientId.set(null);
      this.givenName.set(null);
      this.familyName.set(null);
    }
  }

  /** Instancie le client Keycloak du realm et du client de l'application (isolé pour être remplacé dans les tests). */
  private createKeycloak(config: AuthConfig): Keycloak {
    return new Keycloak({ url: config.url, realm: config.realm, clientId: config.clientId });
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
    this.establishments.set(parseEstablishmentsClaim(parsed?.['establishments']));
    const professionalId = parsed?.['professional_id'];
    this.professionalId.set(typeof professionalId === 'string' && professionalId !== '' ? professionalId : null);
    const patientId = parsed?.['patient_id'];
    this.patientId.set(typeof patientId === 'string' && patientId !== '' ? patientId : null);
    this.givenName.set(nameClaim(parsed?.['given_name']));
    this.familyName.set(nameClaim(parsed?.['family_name']));
  }

  /**
   * Force le renouvellement du jeton (`updateToken(-1)`) et relit ses claims (D7). Retourne `false` sans Keycloak actif ou si
   * le renouvellement échoue (session expirée, fournisseur d'identité indisponible).
   */
  async refreshToken(): Promise<boolean> {
    if (!this.keycloak) {
      return false;
    }
    try {
      await this.keycloak.updateToken(-1);
    } catch {
      return false;
    }
    this.syncProfileFromToken();
    return true;
  }

  /**
   * Jeton d'accès valable au moins 30 secondes, renouvelé au besoin (`updateToken(30)`) puis relu : à utiliser avant chaque
   * appel d'API. Le jeton d'accès vit 5 minutes alors que la session Keycloak dure bien plus ; sans ce renouvellement, un jeton
   * expiré est envoyé et l'API répond 401 (recette de l'itération 12). Si le renouvellement échoue (session réellement expirée,
   * fournisseur d'identité injoignable), le jeton courant est rendu tel quel et le serveur le refuse. Sans Keycloak actif :
   * le jeton de développement, ou `null`.
   */
  async getValidAccessToken(): Promise<string | null> {
    if (!this.isKeycloakEnabled() || !this.keycloak) {
      return this.getAccessToken();
    }
    try {
      if (await this.keycloak.updateToken(30)) {
        this.syncProfileFromToken();
      }
    } catch {
      // Renouvellement impossible : le serveur refusera le jeton courant et l'interface invitera à se reconnecter.
    }
    return this.keycloak.token ?? null;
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

  /** Redirect to Keycloak login; returns to the app root by default, or to `path` (ex. un lien d'invitation). */
  login(path = '/'): void {
    this.keycloak?.login({
      redirectUri: window.location.origin + path,
    });
  }

  logout(): void {
    this.endSession();
    this.keycloak?.logout({
      redirectUri: window.location.origin + '/',
    });
  }

  private endSession(): void {
    for (const handler of this.sessionEndHandlers) {
      handler();
    }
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
