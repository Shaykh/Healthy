import { HttpBackend, HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Translation, TranslocoLoader } from '@jsverse/transloco';
import { Observable } from 'rxjs';

/**
 * Charge les fichiers de traduction `/i18n/<langue>.json`, servis par l'application elle-même.
 *
 * Le `HttpClient` est construit sur `HttpBackend` pour contourner les intercepteurs : ces fichiers statiques ne doivent
 * être ni préfixés par l'URL de la Gateway (`gatewayBaseUrlInterceptor`, REV-07-002) ni accompagnés du jeton Bearer et de
 * l'en-tête de corrélation réservés aux appels d'API.
 */
@Injectable({ providedIn: 'root' })
export class TranslocoHttpLoader implements TranslocoLoader {
  private readonly http = new HttpClient(inject(HttpBackend));

  getTranslation(lang: string): Observable<Translation> {
    return this.http.get<Translation>(`/i18n/${lang}.json`);
  }
}
