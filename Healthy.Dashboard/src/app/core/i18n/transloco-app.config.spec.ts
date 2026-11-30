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

    // Transloco charge la langue et son repli, avec des tentatives successives : toute requête en attente échoue (500).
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
  });
});
