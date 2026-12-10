import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { Api, listPendingProfessionalVerifications } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { GATEWAY_CONFIG } from '@healthy/shared/http';

import { appConfig } from './app.config';

/** Laisse l'intercepteur d'authentification renouveler le jeton (asynchrone) avant d'inspecter les requêtes émises. */
const flushPromises = (): Promise<void> => new Promise((resolve) => setTimeout(resolve, 0));

describe('appConfig (backoffice)', () => {
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      // Le backend de test remplace le XHR de l'application, les fournisseurs et intercepteurs de appConfig restent en place.
      providers: [...appConfig.providers, provideHttpClientTesting()],
    });
    controller = TestBed.inject(HttpTestingController);
  });

  afterEach(() => controller.verify());

  it('Given_TheGeneratedApiClient_When_ACallIsMade_Then_ItTargetsTheGatewayWithTheBearerToken', async () => {
    // Recette de l'itération 12 : sans provideHealthyApi, le client généré visait https://api.healthy.ci (« Erreur réseau »).
    vi.spyOn(TestBed.inject(AuthService), 'getAccessToken').mockReturnValue('jwt-1');
    const gatewayUrl = TestBed.inject(GATEWAY_CONFIG).gatewayUrl;

    const call = TestBed.inject(Api).invoke(listPendingProfessionalVerifications, { page: 1, pageSize: 100 });

    await flushPromises();
    const request = controller.expectOne((r) => r.url === `${gatewayUrl}/api/v1/verifications/professionals`);
    expect(request.request.headers.get('Authorization')).toBe('Bearer jwt-1');
    request.flush({ items: [], page: 1, pageSize: 100, totalCount: 0 });
    await expect(call).resolves.toMatchObject({ items: [] });
  });
});
