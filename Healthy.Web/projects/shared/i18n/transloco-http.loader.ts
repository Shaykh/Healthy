import { HttpBackend, HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Translation, TranslocoLoader } from '@jsverse/transloco';
import { Observable, catchError, forkJoin, map, of } from 'rxjs';

import { mergeTranslations } from './merge-translations';

/**
 * Charge les traductions d'une langue : `/i18n/shared/<langue>.json` (clés communes à toutes les applications, publiées par
 * `shared/i18n/assets`) puis `/i18n/<langue>.json` (clés de l'application), fusionnés en profondeur, les clés de l'application
 * l'emportant (D9). Les deux fichiers sont servis par l'application elle-même.
 *
 * Le `HttpClient` est construit sur `HttpBackend` pour contourner les intercepteurs : ces fichiers statiques ne doivent
 * être ni préfixés par l'URL de la Gateway (`gatewayBaseUrlInterceptor`, REV-07-002) ni accompagnés du jeton Bearer et de
 * l'en-tête de corrélation réservés aux appels d'API.
 *
 * Un échec de chargement est absorbé (traductions vides : les libellés de la langue de repli `en` s'affichent si seule la langue choisie échoue,
 * les clés si toutes échouent) : le pipe `transloco` de la bibliothèque s'abonne sans
 * gestionnaire d'erreur et laissait sinon remonter une erreur RxJS non gérée quand la langue et son repli échouent (REV-07-018).
 * Conséquences : la langue en échec n'est pas rechargée avant un rechargement de la page, et les nouvelles tentatives intégrées de Transloco
 * (`failedRetries`) ne se déclenchent plus, l'échec étant transformé en succès avant qu'elles ne le voient (limite assumée, REV-08-002).
 */
@Injectable({ providedIn: 'root' })
export class TranslocoHttpLoader implements TranslocoLoader {
  private readonly http = new HttpClient(inject(HttpBackend));

  getTranslation(lang: string): Observable<Translation> {
    const load = (url: string): Observable<Translation> =>
      this.http.get<Translation>(url).pipe(catchError(() => of({})));
    return forkJoin([load(`/i18n/shared/${lang}.json`), load(`/i18n/${lang}.json`)]).pipe(
      map(([shared, app]) => mergeTranslations(shared, app)),
    );
  }
}
