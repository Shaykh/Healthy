import { isDevMode } from '@angular/core';
import { provideTransloco } from '@jsverse/transloco';

import { TranslocoHttpLoader } from './transloco-http.loader';

/** localStorage key for persisted UI language (`fr` | `en`). */
export const TRANSLATION_STORAGE_LANG_KEY = 'healthy.lang';

export function provideAppTransloco() {
  return provideTransloco({
    config: {
      availableLangs: ['fr', 'en'],
      defaultLang: 'fr',
      fallbackLang: 'fr',
      reRenderOnLangChange: true,
      prodMode: !isDevMode(),
      missingHandler: {
        logMissingKey: isDevMode(),
        useFallbackTranslation: true,
        allowEmpty: false,
      },
    },
    loader: TranslocoHttpLoader,
  });
}
