import { TestBed } from '@angular/core/testing';
import Keycloak from 'keycloak-js';

import { AUTH_CONFIG, AuthConfig } from './auth.config';
import { AUTH_SESSION_END, AuthService, parseEstablishmentsClaim } from './auth.service';

/** Faux Keycloak renvoyé par `createKeycloak` : `init` programmable, jeton lu par `syncProfileFromToken`. */
class FakeKeycloak {
  token: string | undefined = 'fake-token';
  tokenParsed: unknown = {};
  initOptions: unknown;
  initResult: boolean | Error = true;
  onAuthLogout?: () => void;
  onTokenExpired?: () => void;
  updateToken = vi.fn().mockResolvedValue(true);

  init(options: unknown): Promise<boolean> {
    this.initOptions = options;
    return this.initResult instanceof Error ? Promise.reject(this.initResult) : Promise.resolve(this.initResult);
  }
}

interface Internals {
  createKeycloak: (config: AuthConfig) => FakeKeycloak;
}

const ESTABLISHMENTS = [
  { id: '11111111-1111-4111-8111-111111111111', roles: ['practitioner'] },
  { id: '22222222-2222-4222-8222-222222222222', roles: ['secretary'] },
];

describe('AuthService initialisation par application (D11)', () => {
  const create = (config: AuthConfig, fake: FakeKeycloak): { service: AuthService; factory: ReturnType<typeof vi.fn> } => {
    TestBed.configureTestingModule({ providers: [{ provide: AUTH_CONFIG, useValue: config }] });
    const service = TestBed.inject(AuthService);
    const factory = vi.fn().mockReturnValue(fake);
    (service as unknown as Internals).createKeycloak = factory as unknown as Internals['createKeycloak'];
    return { service, factory };
  };

  it.each([
    { app: 'patient-web', realm: 'patients', clientId: 'healthy-patient-web' },
    { app: 'pro-portal', realm: 'professionals', clientId: 'healthy-pro-web' },
    { app: 'backoffice', realm: 'professionals', clientId: 'healthy-backoffice' },
  ])('Given_ConfigurationOf_$app_When_Initialised_Then_KeycloakUsesItsRealmAndClientWithPkce', async ({ realm, clientId }) => {
    const config: AuthConfig = { enabled: true, url: 'http://localhost:8080', realm, clientId };
    const fake = new FakeKeycloak();
    const { service, factory } = create(config, fake);

    await service.initKeycloak();

    expect(factory).toHaveBeenCalledWith(config);
    expect(fake.initOptions).toMatchObject({ onLoad: 'check-sso', pkceMethod: 'S256' });
  });

  it('Given_TokenWithEstablishmentsClaim_When_Initialised_Then_MembershipsAreExposed', async () => {
    const fake = new FakeKeycloak();
    fake.tokenParsed = { preferred_username: 'pro-multi', establishments: ESTABLISHMENTS };
    const { service } = create({ enabled: true, url: 'http://kc', realm: 'professionals', clientId: 'healthy-pro-web' }, fake);

    await service.initKeycloak();

    expect(service.authenticated()).toBe(true);
    expect(service.preferredUsername()).toBe('pro-multi');
    expect(service.establishments()).toEqual(ESTABLISHMENTS);
  });

  it('Given_NoSession_When_Initialised_Then_NotAuthenticatedAndNoMemberships', async () => {
    const fake = new FakeKeycloak();
    fake.initResult = false;
    const { service } = create({ enabled: true, url: 'http://kc', realm: 'patients', clientId: 'healthy-patient-web' }, fake);

    await service.initKeycloak();

    expect(service.authenticated()).toBe(false);
    expect(service.establishments()).toEqual([]);
  });

  it('Given_KeycloakUnreachable_When_Initialised_Then_ErrorIsExposedAndStateIsCleared', async () => {
    const fake = new FakeKeycloak();
    fake.initResult = new Error('network down');
    const { service } = create({ enabled: true, url: 'http://kc', realm: 'patients', clientId: 'healthy-patient-web' }, fake);

    await service.initKeycloak();

    expect(service.initError()).toBe('network down');
    expect(service.authenticated()).toBe(false);
    expect(service.establishments()).toEqual([]);
  });

  it('Given_ASessionClosedByKeycloak_When_Reported_Then_TheCleanupsRun', async () => {
    const cleanup = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        { provide: AUTH_CONFIG, useValue: { enabled: true, url: 'http://kc', realm: 'patients', clientId: 'healthy-patient-web' } },
        { provide: AUTH_SESSION_END, useValue: cleanup, multi: true },
      ],
    });
    const service = TestBed.inject(AuthService);
    const fake = new FakeKeycloak();
    (service as unknown as Internals).createKeycloak = () => fake;
    await service.initKeycloak();

    fake.onAuthLogout?.();

    expect(cleanup).toHaveBeenCalledOnce();
    expect(service.sessionLost()).toBe(true);
  });

  it('Given_ExpiredToken_When_Refreshed_Then_ProfileIsResynchronised', async () => {
    const fake = new FakeKeycloak();
    fake.tokenParsed = { preferred_username: 'before' };
    const { service } = create({ enabled: true, url: 'http://kc', realm: 'professionals', clientId: 'healthy-pro-web' }, fake);
    await service.initKeycloak();
    fake.tokenParsed = { preferred_username: 'after' };

    fake.onTokenExpired?.();
    await Promise.resolve();
    await Promise.resolve();

    expect(fake.updateToken).toHaveBeenCalledWith(60);
    expect(service.preferredUsername()).toBe('after');
  });
});

describe('AuthService : session fermée côté Keycloak (vraie bibliothèque keycloak-js, réseau simulé)', () => {
  const config: AuthConfig = { enabled: true, url: 'http://kc.test', realm: 'professionals', clientId: 'healthy-pro-web' };
  const jwt = (): string =>
    `x.${btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 300, iat: Math.floor(Date.now() / 1000), preferred_username: 'awa' }))}.x`;
  const tokens = (): Response =>
    new Response(JSON.stringify({ access_token: jwt(), refresh_token: jwt() }), { status: 200 });

  afterEach(() => vi.unstubAllGlobals());

  /** Session ouverte par la vraie bibliothèque : jetons fournis à `init`, qui les renouvelle aussitôt. */
  const openSession = async (): Promise<{ service: AuthService; fetchMock: ReturnType<typeof vi.fn> }> => {
    const fetchMock = vi.fn().mockImplementation(() => Promise.resolve(tokens()));
    vi.stubGlobal('fetch', fetchMock);
    TestBed.configureTestingModule({ providers: [{ provide: AUTH_CONFIG, useValue: config }] });
    const service = TestBed.inject(AuthService);
    const real = new Keycloak({ url: config.url, realm: config.realm, clientId: config.clientId });
    const init = real.init.bind(real);
    real.init = (options) => init({ ...options, onLoad: undefined, token: jwt(), refreshToken: jwt() });
    (service as unknown as { createKeycloak: () => Keycloak }).createKeycloak = () => real;
    await service.initKeycloak();
    expect(service.initError()).toBeNull();
    expect(service.authenticated()).toBe(true);
    return { service, fetchMock };
  };

  it('Given_AnOpenSession_When_KeycloakRefusesTheRenewal_Then_SessionIsReportedLost', async () => {
    const { service, fetchMock } = await openSession();
    expect(service.sessionLost()).toBe(false);
    fetchMock.mockImplementation(() => Promise.resolve(new Response('{"error":"invalid_grant"}', { status: 400 })));

    expect(await service.refreshToken()).toBe(false);

    expect(service.sessionLost()).toBe(true);
    // La garde de connexion ne redirige pas d'elle-même : pas de boucle.
    expect(service.isLoggedIn()).toBe(true);
  });

  it.each([
    { failure: 'network cut', answer: () => Promise.reject(new TypeError('Failed to fetch')) },
    { failure: 'server error', answer: () => Promise.resolve(new Response('', { status: 503 })) },
  ])('Given_AnOpenSession_When_RenewalFailsWithA_$failure_Then_SessionIsKept', async ({ answer }) => {
    const { service, fetchMock } = await openSession();
    fetchMock.mockImplementation(answer);

    expect(await service.refreshToken()).toBe(false);

    expect(service.sessionLost()).toBe(false);
    expect(service.getAccessToken()).not.toBeNull();
  });
});

describe('parseEstablishmentsClaim', () => {
  it('Given_AnArrayOfMemberships_When_Parsed_Then_IdsAndRolesAreKept', () => {
    expect(parseEstablishmentsClaim(ESTABLISHMENTS)).toEqual(ESTABLISHMENTS);
  });

  it('Given_AJsonString_When_Parsed_Then_ItIsDecoded', () => {
    expect(parseEstablishmentsClaim(JSON.stringify(ESTABLISHMENTS))).toEqual(ESTABLISHMENTS);
  });

  it('Given_AnEntryWithoutRolesArray_When_Parsed_Then_RolesAreEmpty', () => {
    expect(parseEstablishmentsClaim([{ id: 'est-1' }, { id: 'est-2', roles: 'secretary' }])).toEqual([
      { id: 'est-1', roles: [] },
      { id: 'est-2', roles: [] },
    ]);
  });

  it('Given_EntriesWithoutValidId_When_Parsed_Then_TheyAreIgnored', () => {
    expect(parseEstablishmentsClaim([{ roles: ['x'] }, { id: '  ' }, null, 3, { id: 'est-1', roles: ['a', 4, ''] }])).toEqual([
      { id: 'est-1', roles: ['a'] },
    ]);
  });

  it('Given_DuplicateIds_When_Parsed_Then_TheFirstOccurrenceIsKept', () => {
    expect(parseEstablishmentsClaim([{ id: 'a', roles: ['x'] }, { id: 'a', roles: ['y'] }])).toEqual([{ id: 'a', roles: ['x'] }]);
  });

  it.each([undefined, null, '', 'not json', '{"id":"a"}', 42, {}])('Given_Unusable_%s_When_Parsed_Then_Empty', (raw) => {
    expect(parseEstablishmentsClaim(raw)).toEqual([]);
  });
});
