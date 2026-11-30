import { TestBed } from '@angular/core/testing';
import { MatPaginatorIntl } from '@angular/material/paginator';
import { Translation, TranslocoLoader, TranslocoService, provideTransloco } from '@jsverse/transloco';
import { Observable, firstValueFrom, of, throwError } from 'rxjs';

import { provideTestTransloco } from '../../testing/transloco-testing';
import { TranslocoPaginatorIntl } from './transloco-paginator-intl';

const EN = {
  ui: {
    paginator: {
      itemsPerPage: 'Rows per page',
      nextPage: 'Next page',
      previousPage: 'Previous page',
      firstPage: 'First page',
      lastPage: 'Last page',
      range: 'Showing {{start}} to {{end}} of {{length}}',
      rangeEmpty: 'No results',
    },
  },
};

const FR = {
  ui: {
    paginator: {
      itemsPerPage: 'Lignes par page',
      nextPage: 'Page suivante',
      previousPage: 'Page précédente',
      firstPage: 'Première page',
      lastPage: 'Dernière page',
      range: 'Affichage de {{start}} à {{end}} sur {{length}}',
      rangeEmpty: 'Aucun résultat',
    },
  },
};

/** Laisse les abonnements asynchrones de Transloco (chargement de langue) se terminer. */
const settle = (): Promise<void> => new Promise((resolve) => setTimeout(resolve));

describe('TranslocoPaginatorIntl', () => {
  let intl: MatPaginatorIntl;
  let transloco: TranslocoService;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN, fr: FR }),
        { provide: MatPaginatorIntl, useClass: TranslocoPaginatorIntl },
      ],
    });
    transloco = TestBed.inject(TranslocoService);
    intl = TestBed.inject(MatPaginatorIntl);
    await firstValueFrom(transloco.load('en'));
    await settle();
  });

  it('Given_English_When_Created_Then_LabelsAreEnglish', () => {
    expect(intl.itemsPerPageLabel).toBe('Rows per page');
    expect(intl.nextPageLabel).toBe('Next page');
    expect(intl.previousPageLabel).toBe('Previous page');
    expect(intl.firstPageLabel).toBe('First page');
    expect(intl.lastPageLabel).toBe('Last page');
  });

  it('Given_FirstPage_When_RangeLabel_Then_ShowsStartAndEnd', () => {
    expect(intl.getRangeLabel(0, 10, 25)).toBe('Showing 1 to 10 of 25');
  });

  it('Given_LastPartialPage_When_RangeLabel_Then_EndIsClampedToLength', () => {
    expect(intl.getRangeLabel(2, 10, 25)).toBe('Showing 21 to 25 of 25');
  });

  it('Given_NoItems_When_RangeLabel_Then_ShowsNoResults', () => {
    expect(intl.getRangeLabel(0, 10, 0)).toBe('No results');
  });

  it('Given_LanguageSwitch_When_French_Then_LabelsAreFrenchAndChangesEmitted', async () => {
    let changes = 0;
    intl.changes.subscribe(() => changes++);

    transloco.setActiveLang('fr');
    await firstValueFrom(transloco.load('fr'));
    await settle();

    expect(intl.itemsPerPageLabel).toBe('Lignes par page');
    expect(intl.nextPageLabel).toBe('Page suivante');
    expect(intl.getRangeLabel(0, 20, 45)).toBe('Affichage de 1 à 20 sur 45');
    expect(intl.getRangeLabel(0, 20, 0)).toBe('Aucun résultat');
    expect(changes).toBeGreaterThan(0);
  });
});

/** Chargeur dont le français échoue (panne réseau ou fichier absent), l'anglais est servi. */
class FailingFrenchLoader implements TranslocoLoader {
  getTranslation(lang: string): Observable<Translation> {
    return lang === 'fr' ? throwError(() => new Error('Failed to load fr')) : of(EN);
  }
}

describe('TranslocoPaginatorIntl with a failing language load', () => {
  it('Given_FrenchLoadFails_When_LanguageSwitchesBackToEnglish_Then_IntlStillFollowsLanguage', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideTransloco({
          config: { availableLangs: ['en', 'fr'], defaultLang: 'en', reRenderOnLangChange: true },
          loader: FailingFrenchLoader,
        }),
        { provide: MatPaginatorIntl, useClass: TranslocoPaginatorIntl },
      ],
    });
    const transloco = TestBed.inject(TranslocoService);
    const intl = TestBed.inject(MatPaginatorIntl);
    await firstValueFrom(transloco.load('en'));
    await settle();
    let changes = 0;
    intl.changes.subscribe(() => changes++);

    transloco.setActiveLang('fr');
    await settle();
    const afterFailure = changes;
    transloco.setActiveLang('en');
    await settle();

    expect(intl.itemsPerPageLabel).toBe('Rows per page');
    expect(changes).toBeGreaterThan(afterFailure);
  });
});
