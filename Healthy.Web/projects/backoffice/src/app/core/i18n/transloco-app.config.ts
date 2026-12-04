import { isDevMode } from '@angular/core';
import { provideTransloco } from '@jsverse/transloco';

import { TranslocoHttpLoader } from './transloco-http.loader';

/** localStorage key for persisted UI language (`en` | `fr`). */
export const TRANSLATION_STORAGE_LANG_KEY = 'healthy.lang';

export function provideAppTransloco() {
  return provideTransloco({
    config: {
      availableLangs: ['en', 'fr'],
      defaultLang: 'en',
      fallbackLang: 'en',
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
