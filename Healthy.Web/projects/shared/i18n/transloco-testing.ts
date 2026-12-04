import { Translation, TranslocoLoader, provideTransloco } from '@jsverse/transloco';
import { Observable, of } from 'rxjs';

/**
 * Fournit Transloco avec des traductions en mémoire pour les tests de composants (une entrée par langue).
 * La langue active est `lang` (`en` par défaut).
 */
export function provideTestTransloco(
  translations: Record<string, Translation>,
  lang = 'en',
): ReturnType<typeof provideTransloco> {
  class InMemoryLoader implements TranslocoLoader {
    getTranslation(requested: string): Observable<Translation> {
      return of(translations[requested] ?? {});
    }
  }
  return provideTransloco({
    config: {
      availableLangs: Object.keys(translations),
      defaultLang: lang,
      reRenderOnLangChange: true,
    },
    loader: InMemoryLoader,
  });
}

/**
 * Traductions anglaises du groupe `httpError` (messages de `httpErrorDetail`), à intégrer au dictionnaire d'un test de composant
 * qui affiche une erreur HTTP : `{ ...HTTP_ERROR_EN, patients: { ... } }`.
 */
export const HTTP_ERROR_EN = {
  httpError: {
    network: 'Network error.',
    validation: 'The submitted data is invalid.',
    unauthorized: 'Unauthorized.',
    forbidden: 'Forbidden.',
    notFound: 'Not found.',
    conflict: 'Conflict with the current state of the data.',
    tooManyRequests: 'Too many requests.',
    server: 'Server error.',
    generic: 'HTTP error {{status}}.',
    unexpected: 'An unexpected error occurred.',
  },
};
