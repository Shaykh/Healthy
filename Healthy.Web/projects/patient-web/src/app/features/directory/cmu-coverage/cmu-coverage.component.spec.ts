import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { CoverageCatalog, DirectoryEntry, getCoverageCatalog, getEstablishmentPublicProfile, PagedDirectoryEntries, searchDirectory } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, T } from '../../../testing/translations';
import { CmuCoverageComponent } from './cmu-coverage.component';

const CATALOG: CoverageCatalog = {
  source: 'FICTIF - recette',
  referenceDate: '2026-12-01',
  updatedAt: '2026-12-10T09:30:00Z',
  coveredServices: [
    { code: 'C1', label: 'Consultation', patientShareRate: 0.1 },
    { code: 'C2', label: 'Soins infirmiers', patientShareRate: 0 },
  ],
  conventionedEstablishmentIds: ['e-1', 'e-2'],
};

describe('CmuCoverageComponent (US-028, RG-029)', () => {
  let api: FakeApi;
  let screen: ScreenHarness;

  const entry = (id: string, displayName: string | undefined, kind: 'establishment' | 'professional' = 'establishment'): DirectoryEntry =>
    ({ id, kind, displayName, commune: 'cocody', acceptsCmu: true }) as DirectoryEntry;

  const DEFAULT_ENTRIES = [entry('e-1', 'Clinique du Plateau'), entry('p-1', 'Dr Kouassi', 'professional')];

  const open = async (handler: () => CoverageCatalog = () => CATALOG, entries: DirectoryEntry[] = DEFAULT_ENTRIES, search?: (params?: unknown) => PagedDirectoryEntries): Promise<void> => {
    api = new FakeApi().on(getCoverageCatalog, handler).on(
      searchDirectory,
      search ?? ((): PagedDirectoryEntries => ({ items: entries, page: 1, pageSize: 50, totalCount: entries.length })),
    );
    TestBed.configureTestingModule({ providers: [provideRouter([{ path: 'coverage', component: CmuCoverageComponent }, { path: 'search', children: [] }]), provideTestTransloco({ en: EN }), provideFakeApi(api)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/coverage');
    screen = new ScreenHarness(harness.fixture);
    await screen.settle();
  };

  it('Given_ACatalogue_When_Opened_Then_ServicesAndPatientSharesAreListed', async () => {
    await open();

    const rows = screen.el.querySelectorAll('li.coverage-cmu__service');
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('Consultation');
    expect(rows[0].textContent).toContain('You pay 10%');
    expect(rows[1].textContent).toContain('You pay 0%');
  });

  it('Given_ACatalogue_When_Opened_Then_TheUpdateDateAndTheSourceAreShown', async () => {
    await open();

    expect(screen.text('.coverage-cmu__updated')).toContain('Catalogue updated on 2026-12-10');
    expect(screen.text('.coverage-cmu__source')).toContain('FICTIF - recette');
  });

  it('Given_ConventionedEstablishments_When_Opened_Then_TheirNamesLinkToTheirRecordAndTheCountIsShown', async () => {
    await open();

    expect(screen.text('.coverage-cmu__count')).toContain('2 establishment(s) under agreement');
    const links = Array.from(screen.el.querySelectorAll('a.coverage-cmu__establishment'));
    expect(links.map((a) => a.textContent?.trim())).toEqual(['Clinique du Plateau']);
    expect(links[0].getAttribute('href')).toBe('/directory/establishments/e-1');
  });

  it('Given_ACatalogue_When_Opened_Then_ALinkOpensTheSearchRestrictedToCmu', async () => {
    await open();

    expect(screen.el.querySelector('a.coverage-cmu__find')?.getAttribute('href')).toBe('/search?acceptsCmu=true');
  });

  it('Given_NoCatalogueImportedYet_When_Opened_Then_AFriendlyMessageReplacesTheTechnicalError', async () => {
    await open(() => {
      throw problem(404, 'compliance.coverage_catalog_missing');
    });

    expect(screen.text('.coverage-cmu__missing')).toContain(T.directory.coverage.missing);
    expect(screen.el.querySelector('.coverage-cmu__error')).toBeNull();
    expect(screen.el.querySelector('li.coverage-cmu__service')).toBeNull();
  });

  it('Given_ACatalogueWithoutServicesNorEstablishments_When_Opened_Then_EmptyMentionsAreShown', async () => {
    await open(() => ({ source: 'S', referenceDate: '2026-12-01', updatedAt: '2026-12-10T09:30:00Z' }));

    expect(screen.el.querySelector('li.coverage-cmu__service')).toBeNull();
    expect(screen.text('.coverage-cmu')).toContain(T.directory.coverage.servicesEmpty);
    expect(screen.text('.coverage-cmu__count')).toContain('0 establishment(s) under agreement');
    expect(api.paramsOf(getEstablishmentPublicProfile)).toHaveLength(0);
  });

  it('Given_ACatalogueWithoutSourceNorReferenceDate_When_Opened_Then_ThoseLinesAreOmitted', async () => {
    await open(() => ({ updatedAt: '2026-12-10T09:30:00Z', coveredServices: [] }));

    expect(screen.el.querySelector('.coverage-cmu__source')).toBeNull();
    expect(screen.el.querySelector('.coverage-cmu__reference')).toBeNull();
  });

  it('Given_AnEntryWithoutName_When_Naming_Then_ItIsLeftOut', async () => {
    await open(() => CATALOG, [entry('e-1', undefined)]);

    expect(screen.el.querySelectorAll('a.coverage-cmu__establishment')).toHaveLength(0);
    expect(screen.text('.coverage-cmu__count')).toContain('2 establishment(s) under agreement');
  });

  it('Given_ACatalogueOf30Establishments_When_Opened_Then_OneSearchRequestNamesThemAndNoRecordIsRead', async () => {
    const ids = Array.from({ length: 30 }, (_, i) => 'e-' + i);
    const entries = ids.map((id, i) => entry(id, 'Clinique ' + i));
    await open(() => ({ ...CATALOG, conventionedEstablishmentIds: ids }), entries);

    expect(api.paramsOf(searchDirectory)).toEqual([{ acceptsCmu: true, fields: 'id,displayName,commune', pageSize: 50, page: 1 }]);
    expect(api.paramsOf(getEstablishmentPublicProfile)).toHaveLength(0);
    expect(screen.el.querySelectorAll('a.coverage-cmu__establishment')).toHaveLength(30);
    expect(screen.text('.coverage-cmu__count')).toContain('30 establishment(s) under agreement');
  });

  it('Given_ResultsSpreadOverSeveralPages_When_Naming_Then_PagesAreReadUntil30AreNamedAndNoFurther', async () => {
    const pageOf = (page: number): DirectoryEntry[] => Array.from({ length: 20 }, (_, i) => entry('e-' + page + '-' + i, 'Clinique ' + page + '-' + i));
    await open(() => CATALOG, [], (params?: unknown) => {
      const page = (params as { page: number }).page;
      return { items: pageOf(page), page, pageSize: 50, totalCount: 400 };
    });

    expect(api.paramsOf(searchDirectory).map((p) => (p as { page: number }).page)).toEqual([1, 2]);
    expect(screen.el.querySelectorAll('a.coverage-cmu__establishment')).toHaveLength(30);
  });

  it('Given_AFailingSearch_When_Naming_Then_TheCatalogueIsStillShownWithoutNames', async () => {
    await open(() => CATALOG, [], () => {
      throw problem(500, 'common.internal');
    });

    expect(screen.el.querySelector('li.coverage-cmu__service')).not.toBeNull();
    expect(screen.el.querySelector('.coverage-cmu__error')).toBeNull();
    expect(screen.el.querySelectorAll('a.coverage-cmu__establishment')).toHaveLength(0);
  });

  it('Given_ANotFoundWithAnotherCode_When_Opened_Then_ItIsAnErrorNotTheMissingCatalogueMessage', async () => {
    await open(() => {
      throw problem(404, 'common.route_not_found');
    });

    expect(screen.el.querySelector('.coverage-cmu__error')).not.toBeNull();
    expect(screen.el.querySelector('.coverage-cmu__missing')).toBeNull();
  });

  it('Given_AServerError_When_Opened_Then_ADangerMessageIsShown', async () => {
    await open(() => {
      throw problem(500, 'common.internal');
    });

    expect(screen.el.querySelector('.coverage-cmu__error')).not.toBeNull();
    expect(screen.el.querySelector('.coverage-cmu__missing')).toBeNull();
  });
});
