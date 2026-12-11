import { Api } from '@healthy/shared/api';

/** Appel enregistré par {@link FakeApi}. */
export interface RecordedCall {
  fn: unknown;
  params: unknown;
}

/**
 * Faux client d'API pour les tests des écrans : un gestionnaire par fonction générée (`getMyProfessionalProfile`, ...) ;
 * un gestionnaire peut lever une `HttpErrorResponse` pour simuler un problem+json. Les appels sont enregistrés.
 */
export class FakeApi {
  readonly calls: RecordedCall[] = [];
  private readonly handlers = new Map<unknown, (params: unknown) => unknown>();

  /** Définit la réponse d'une fonction générée. */
  on(fn: unknown, handler: (params: never) => unknown): this {
    this.handlers.set(fn, handler as (params: unknown) => unknown);
    return this;
  }

  /** Paramètres des appels d'une fonction, dans l'ordre. */
  paramsOf(fn: unknown): unknown[] {
    return this.calls.filter((call) => call.fn === fn).map((call) => call.params);
  }

  invoke(fn: unknown, params?: unknown): Promise<unknown> {
    this.calls.push({ fn, params });
    const handler = this.handlers.get(fn);
    if (!handler) {
      return Promise.reject(new Error('No handler for ' + String((fn as { PATH?: string }).PATH)));
    }
    return Promise.resolve().then(() => handler(params));
  }
}

/** Fournisseur de test : substitue le client d'API généré par un {@link FakeApi}. */
export const provideFakeApi = (fake: FakeApi): { provide: typeof Api; useValue: FakeApi } => ({ provide: Api, useValue: fake });
