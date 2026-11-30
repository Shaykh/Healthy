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
