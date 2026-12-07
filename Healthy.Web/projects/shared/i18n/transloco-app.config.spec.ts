import { provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { config } from 'rxjs';

import { provideAppTransloco } from './transloco-app.config';

@Component({
  imports: [TranslocoPipe],
  template: '<span class="label">{{ "shell.signIn" | transloco }}</span>',
})
class LabelComponent {}

/** Laisse les abonnements asynchrones de Transloco se terminer. */
const settle = (): Promise<void> => new Promise((resolve) => setTimeout(resolve));

describe('provideAppTransloco', () => {
  afterEach(() => {
    config.onUnhandledError = null;
  });

  it('Given_AllLanguagesFailToLoad_When_RenderingTranslatedLabel_Then_NoUnhandledErrorAndApplicationSurvives', async () => {
    // REV-07-018 : le pipe `transloco` s'abonne sans gestionnaire d'erreur ; le chargeur de l'application absorbe donc l'échec.
    const unhandled: unknown[] = [];
    config.onUnhandledError = (err) => unhandled.push(err);
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withXhr()), provideHttpClientTesting(), provideAppTransloco()],
    });
    const controller = TestBed.inject(HttpTestingController);
    TestBed.inject(TranslocoService).setActiveLang('fr');
    const fixture = TestBed.createComponent(LabelComponent);
    fixture.detectChanges();

    // Transloco charge la langue et son repli ; le chargeur absorbant l'échec, aucune nouvelle tentative n'a lieu : la boucle sert à vider les requêtes en attente (toutes échouent, 500).
    for (let round = 0; round < 10; round++) {
      await settle();
      for (const req of controller.match(() => true)) {
        if (!req.cancelled) {
          req.flush('boom', { status: 500, statusText: 'Server Error' });
        }
      }
    }
    await settle();
    fixture.detectChanges();

    expect(unhandled).toEqual([]);
    expect(fixture.nativeElement.querySelector('.label')).not.toBeNull();
    // Toutes les langues échouent : la clé s'affiche à la place du libellé (REV-08-002).
    expect(fixture.nativeElement.querySelector('.label').textContent).toBe('shell.signIn');
  });

  it('Given_OnlyEnglishFailsToLoad_When_RenderingTranslatedLabel_Then_FrenchFallbackLabelShown', async () => {
    // REV-08-002 : le comportement réel du repli (français depuis le 04/12/2026). L'anglais échoue (500), le français est servi.
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withXhr()), provideHttpClientTesting(), provideAppTransloco()],
    });
    const controller = TestBed.inject(HttpTestingController);
    TestBed.inject(TranslocoService).setActiveLang('en');
    const fixture = TestBed.createComponent(LabelComponent);
    fixture.detectChanges();

    let englishRequests = 0;
    for (let round = 0; round < 10; round++) {
      await settle();
      for (const req of controller.match(() => true)) {
        if (req.cancelled) {
          continue;
        }
        if (req.request.url.endsWith('/en.json')) {
          englishRequests++;
          req.flush('boom', { status: 500, statusText: 'Server Error' });
        } else {
          req.flush({ shell: { signIn: 'Sign in (fr)' } });
        }
      }
    }
    await settle();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.label').textContent).toBe('Sign in (fr)');
    // REV-08-013 : une seule requête par fichier pour la langue en échec (partagé et application), donc aucune nouvelle tentative de Transloco.
    expect(englishRequests).toBe(2);
  });
});
