import { By } from '@angular/platform-browser';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import {
  getProfessionalPublicProfile,
  listReferentials,
  PagedDirectoryEntries,
  searchDirectory,
} from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { LeafletLoader, MapComponent } from '@healthy/shared/map';

import { REDUCED_DATA_KEY } from '../../../core/reduced-data';
import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR, T } from '../../../testing/translations';
import { SearchComponent } from './search.component';

const PAGE: PagedDirectoryEntries = {
  page: 1,
  pageSize: 20,
  totalCount: 45,
  items: [
    { id: 'p-1', kind: 'professional', siteId: 's-1', location: { latitude: 5.3, longitude: -4.1 }, displayName: 'Dr Awa Kouassi', specialties: ['pediatrics'], commune: 'yopougon', neighbourhood: 'yopougon-sicogi', landmark: 'Près du marché', feeMinXof: 15000, verified: true, acceptsCmu: true, distanceMeters: 1250 },
    { id: 'e-1', kind: 'establishment', siteId: 's-9', displayName: 'Clinique du Plateau', specialties: [], commune: 'plateau', verified: false, acceptsCmu: false, distanceMeters: 640 },
  ],
};

describe('SearchComponent (US-020 à US-022, US-027, D10, D12)', () => {
  let api: FakeApi;
  let screen: ScreenHarness;
  let harness: RouterTestingHarness;
  let notifications: FakeNotifications;
  let loads: number;
  let geolocation: { getCurrentPosition: ReturnType<typeof vi.fn> };

  const searches = (): Record<string, unknown>[] => api.paramsOf(searchDirectory) as Record<string, unknown>[];
  const lastSearch = (): Record<string, unknown> => searches().at(-1) as Record<string, unknown>;

  const open = async (url = '/search', page: PagedDirectoryEntries | (() => PagedDirectoryEntries) = PAGE): Promise<void> => {
    api = new FakeApi()
      .on(searchDirectory, () => (typeof page === 'function' ? page() : page))
      .on(listReferentials, (p: { kind: string }) =>
        p.kind === 'specialties'
          ? [{ code: 'pediatrics', label: 'Pediatrics' }, { code: 'dentistry', label: 'Dentistry' }]
          : p.kind === 'communes'
            ? [{ code: 'yopougon', label: 'Yopougon' }, { code: 'plateau', label: 'Plateau' }]
            : [{ code: 'yopougon-sicogi', label: 'Sicogi', parentCode: 'yopougon' }],
      );
    notifications = new FakeNotifications();
    loads = 0;
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'search', component: SearchComponent }]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        { provide: LeafletLoader, useValue: { load: () => { loads++; return Promise.reject(new Error('no leaflet in tests')); } } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    screen = new ScreenHarness(harness.fixture);
    await screen.settle();
  };

  beforeEach(() => {
    localStorage.removeItem(REDUCED_DATA_KEY);
    geolocation = { getCurrentPosition: vi.fn() };
    Object.defineProperty(navigator, 'geolocation', { value: geolocation, configurable: true });
  });

  afterEach(() => {
    localStorage.removeItem(REDUCED_DATA_KEY);
  });

  it('Given_NoCriteria_When_Opened_Then_TheDefaultSearchIsRunAndEachResultIsShownAsACard', async () => {
    await open();

    expect(lastSearch()).toEqual({ page: 1, pageSize: 20, sort: 'availability' });
    const cards = screen.el.querySelectorAll('li.result-card');
    expect(cards).toHaveLength(2);
    expect(cards[0].textContent).toContain('Dr Awa Kouassi');
    expect(cards[0].textContent).toContain('Pediatrics');
    expect(cards[0].textContent).toContain('Sicogi');
    expect(cards[0].textContent).toContain('Near: Près du marché');
    expect(cards[0].textContent).toContain('From 15,000\u00a0FCFA');
    expect(cards[0].querySelector('.result-card__verified')).not.toBeNull();
    expect(cards[0].querySelector('.result-card__cmu')).not.toBeNull();
    expect(cards[1].querySelector('.result-card__verified')).toBeNull();
    expect(screen.text('.search__count')).toContain('45 result(s)');
  });

  it('Given_Results_When_Rendered_Then_EachCardLinksToThePublicRecordOfItsKind', async () => {
    await open();

    const links = Array.from(screen.el.querySelectorAll('a.result-card__link')).map((a) => a.getAttribute('href'));
    expect(links).toEqual(['/directory/professionals/p-1', '/directory/establishments/e-1']);
  });

  it('Given_ADistance_When_Rendered_Then_ItIsShownInKilometresOrMetres', async () => {
    await open();

    const distances = Array.from(screen.el.querySelectorAll('.result-card__distance')).map((e) => e.textContent?.trim());
    expect(distances).toEqual(['1.3 km away', '640 m away']);
  });

  it('Given_ACriterionInTheAddress_When_Opened_Then_ItIsSentAndFormFieldsReflectIt', async () => {
    await open('/search?q=pediatre&commune=yopougon&acceptsCmu=true&maxFeeXof=15000&gender=female&mode=teleconsultation&sort=fee&page=2');

    expect(lastSearch()).toEqual({
      q: 'pediatre', commune: 'yopougon', acceptsCmu: true, maxFeeXof: 15000, gender: 'female', mode: 'teleconsultation', sort: 'fee', page: 2, pageSize: 20,
    });
    expect((screen.el.querySelector('.search__query') as HTMLInputElement).value).toBe('pediatre');
    expect((screen.el.querySelector('.search__cmu') as HTMLInputElement).checked).toBe(true);
  });

  it('Given_ATypedQuery_When_Submitted_Then_TheAddressAndTheSearchFollow', async () => {
    await open();

    await screen.fill('.search__query', 'dentiste');
    await screen.submit('form.search__form');

    expect(TestBed.inject(Router).url).toBe('/search?q=dentiste');
    expect(lastSearch()).toMatchObject({ q: 'dentiste', page: 1 });
  });

  it('Given_ASpecialtyShortcut_When_Clicked_Then_TheSpecialtyFilterIsApplied', async () => {
    await open();

    const shortcut = Array.from(screen.el.querySelectorAll<HTMLButtonElement>('button.search__shortcut')).find((b) => b.textContent?.includes('Dentistry'));
    shortcut?.click();
    await screen.settle();

    expect(TestBed.inject(Router).url).toBe('/search?specialty=dentistry');
    expect(lastSearch()).toMatchObject({ specialty: 'dentistry' });
  });

  it('Given_AFilterChange_When_Applied_Then_TheSearchRestartsAtThePageOne', async () => {
    await open('/search?page=3');

    await screen.check('.search__cmu', true);

    expect(TestBed.inject(Router).url).toBe('/search?acceptsCmu=true');
  });

  it('Given_ACommune_When_Chosen_Then_ItsNeighbourhoodsAreOffered', async () => {
    await open('/search?commune=yopougon');

    const options = Array.from(screen.el.querySelectorAll('select.search__neighbourhood option')).map((o) => o.textContent?.trim());
    expect(options).toContain('Sicogi');
  });

  it('Given_MoreThanOnePage_When_GoingToTheNextPage_Then_ThePageParameterIsUsed', async () => {
    await open();

    await screen.click('button.search__next');

    expect(TestBed.inject(Router).url).toBe('/search?page=2');
    expect(lastSearch()).toMatchObject({ page: 2 });
    expect(screen.el.querySelector('button.search__previous')).not.toBeNull();
  });

  it('Given_TheLastPage_When_Displayed_Then_NoNextButtonIsOffered', async () => {
    await open('/search?page=3');

    expect(screen.el.querySelector('button.search__next')).toBeNull();
  });

  it('Given_NoResult_When_Displayed_Then_TheEmptyStateProposesToWidenTheArea', async () => {
    await open('/search?commune=yopougon&lat=5.3&lon=-4.1&radiusKm=5', { page: 1, pageSize: 20, totalCount: 0, items: [] });

    expect(screen.text('.search__empty')).toContain(T.directory.search.empty.title);
    expect(screen.text('.search__widen')).toContain('Widen to 10 km');
    expect(screen.text('.search__clear-commune')).toContain(T.directory.search.empty.clearCommune);
    await screen.click('.search__widen');
    expect(lastSearch()).toMatchObject({ radiusKm: 10 });
  });

  it('Given_NoResultAndNoPosition_When_Displayed_Then_NoRadiusProposalIsMade', async () => {
    await open('/search?q=zzz', { page: 1, pageSize: 20, totalCount: 0, items: [] });

    expect(screen.el.querySelector('.search__widen')).toBeNull();
    expect(screen.el.querySelector('.search__clear-filters')).not.toBeNull();
  });

  it('Given_AnInvalidSearchProblem_When_Run_Then_TheTranslatedMessageIsShown', async () => {
    await open('/search?radiusKm=5', () => {
      throw problem(400, 'directory.invalid_search');
    });

    expect(screen.text('.search__error')).toContain(ERR.directory.invalid_search);
    expect(screen.el.querySelector('li.result-card')).toBeNull();
  });

  it('Given_ASlowSearch_When_Opened_Then_ALoadingMentionIsShownAndNoCountYet', async () => {
    let release: (page: PagedDirectoryEntries) => void = () => undefined;
    await open('/search', () => new Promise<PagedDirectoryEntries>((resolve) => (release = resolve)) as unknown as PagedDirectoryEntries);

    expect(screen.text('.search__loading')).toContain(T.directory.search.loading);
    expect(screen.el.querySelector('.search__count')).toBeNull();
    expect(screen.el.querySelector('.search__error')).toBeNull();
    release(PAGE);
  });

  describe('réponses périmées', () => {
    const second: PagedDirectoryEntries = { page: 1, pageSize: 20, totalCount: 1, items: [{ id: 'p-2', kind: 'professional', displayName: 'Dr Second', siteId: 's-2' }] };

    const openWithStaleFirst = async (settleFirst: (resolve: (page: PagedDirectoryEntries) => void, reject: (error: unknown) => void) => void): Promise<void> => {
      let calls = 0;
      await open('/search', () => {
        calls++;
        return calls === 1
          ? (new Promise<PagedDirectoryEntries>((resolve, reject) => settleFirst(resolve, reject)) as unknown as PagedDirectoryEntries)
          : second;
      });
      await harness.navigateByUrl('/search?q=second');
      await screen.settle();
    };

    it('Given_ASlowFirstSearch_When_ItAnswersAfterTheSecond_Then_TheSecondResultsStay', async () => {
      let late: (page: PagedDirectoryEntries) => void = () => undefined;
      await openWithStaleFirst((resolve) => (late = resolve));

      late(PAGE);
      await screen.settle();

      expect(screen.el.querySelectorAll('li.result-card')).toHaveLength(1);
      expect(screen.text('li.result-card')).toContain('Dr Second');
    });

    it('Given_ASlowFirstSearchThatFails_When_ItFailsAfterTheSecond_Then_NoErrorIsShown', async () => {
      let late: (error: unknown) => void = () => undefined;
      await openWithStaleFirst((_resolve, reject) => (late = reject));

      late(problem(500, 'common.internal'));
      await screen.settle();

      expect(screen.el.querySelector('.search__error')).toBeNull();
      expect(screen.el.querySelectorAll('li.result-card')).toHaveLength(1);
    });
  });

  it('Given_ANetworkFailure_When_Run_Then_AMessageAndARetryButtonAreShown', async () => {
    await open('/search', () => {
      throw problem(500, 'common.internal');
    });

    expect(screen.el.querySelector('.search__error')).not.toBeNull();
    expect(screen.el.querySelector('.search__retry')).not.toBeNull();
  });

  describe('autour de moi (US-021, RG-022)', () => {
    it('Given_TheLocationIsGranted_When_AroundMeIsChosen_Then_PositionAndDefaultRadiusAreSearched', async () => {
      geolocation.getCurrentPosition.mockImplementation((ok: (p: { coords: { latitude: number; longitude: number } }) => void) => ok({ coords: { latitude: 5.35, longitude: -4.02 } }));
      await open();

      await screen.click('button.search__around');

      expect(geolocation.getCurrentPosition).toHaveBeenCalledOnce();
      expect(TestBed.inject(Router).url).toBe('/search?lat=5.35&lon=-4.02');
      expect(lastSearch()).toMatchObject({ lat: 5.35, lon: -4.02, radiusKm: 5 });
      expect(screen.el.querySelector('.search__radius')).not.toBeNull();
    });

    it('Given_TheLocationIsAsked_When_NothingWasClicked_Then_NoPermissionIsRequested', async () => {
      await open();

      expect(geolocation.getCurrentPosition).not.toHaveBeenCalled();
    });

    it('Given_TheLocationIsRefused_When_AroundMeIsChosen_Then_AMessageProposesTheMunicipalityAndNothingBlocks', async () => {
      geolocation.getCurrentPosition.mockImplementation((_ok: unknown, fail: (e: { code: number }) => void) => fail({ code: 1 }));
      await open();

      await screen.click('button.search__around');

      expect(screen.text('.search__position-error')).toContain(T.directory.search.positionDenied);
      expect(screen.el.querySelector('select.search__commune')).not.toBeNull();
      expect(searches()).toHaveLength(1);
    });

    it('Given_NoGeolocationSupport_When_AroundMeIsChosen_Then_TheUnavailableMessageIsShown', async () => {
      Object.defineProperty(navigator, 'geolocation', { value: undefined, configurable: true });
      await open();

      await screen.click('button.search__around');

      expect(screen.text('.search__position-error')).toContain(T.directory.search.positionUnavailable);
    });

    it('Given_APosition_When_TheRadiusIsChanged_Then_ItIsKeptBetweenOneAndFiftyKilometres', async () => {
      await open('/search?lat=5.3&lon=-4.1');
      const radius = screen.el.querySelector('.search__radius') as HTMLInputElement;
      expect(radius.min).toBe('1');
      expect(radius.max).toBe('50');

      await screen.fill('.search__radius', '500', 'change');

      expect(lastSearch()).toMatchObject({ radiusKm: 50 });
    });

    it('Given_APosition_When_Stopped_Then_PositionAndRadiusAreDropped', async () => {
      await open('/search?lat=5.3&lon=-4.1&radiusKm=12');

      await screen.click('.search__clear-position');

      expect(TestBed.inject(Router).url).toBe('/search');
      expect(lastSearch()).not.toHaveProperty('lat');
    });
  });

  describe('mode données réduites (RG-027, D12)', () => {
    it('Given_ReducedDataIsTurnedOn_When_Searching_Then_ASmallerFieldListIsRequestedAndNoMapIsOffered', async () => {
      localStorage.setItem(REDUCED_DATA_KEY, 'true');

      await open('/search?view=map');

      expect(lastSearch()['fields']).toBe('displayName,specialties,commune,neighbourhood,distanceMeters,feeMinXof,verified,acceptsCmu,siteId');
      expect(screen.el.querySelector('button.search__view-map')).toBeNull();
      expect(screen.el.querySelector('app-ui-map')).toBeNull();
      expect(screen.text('.search__map-disabled')).toContain(T.directory.search.map.disabled);
      expect(loads).toBe(0);
      expect(api.paramsOf(getProfessionalPublicProfile)).toHaveLength(0);
    });

    it('Given_TheToggle_When_Switched_Then_TheChoiceIsKeptAndTheSearchIsReloadedWithReducedFields', async () => {
      await open();

      await screen.check('.search__reduced', true);

      expect(localStorage.getItem(REDUCED_DATA_KEY)).toBe('true');
      expect(lastSearch()['fields']).toBeDefined();
      expect(screen.el.querySelector('button.search__view-map')).toBeNull();
    });
  });

  describe('saisies et commandes des filtres', () => {
    const choose = async (selector: string, value: string): Promise<void> => screen.fill(selector, value, 'change');

    it('Given_TheSelectFilters_When_Changed_Then_EachOneIsWrittenToTheAddress', async () => {
      await open('/search?commune=yopougon');

      await choose('.search__specialty', 'dentistry');
      expect(TestBed.inject(Router).url).toBe('/search?specialty=dentistry&commune=yopougon');
      await choose('.search__neighbourhood', 'yopougon-sicogi');
      await choose('.search__gender', 'male');
      await choose('.search__mode', 'home_visit');
      await choose('.search__sort', 'fee');

      expect(lastSearch()).toMatchObject({ specialty: 'dentistry', neighbourhood: 'yopougon-sicogi', gender: 'male', mode: 'home_visit', sort: 'fee' });
    });

    it('Given_AChangedCommune_When_Applied_Then_TheNeighbourhoodIsReset', async () => {
      await open('/search?commune=yopougon&neighbourhood=yopougon-sicogi');

      await choose('.search__commune', 'plateau');

      expect(TestBed.inject(Router).url).toBe('/search?commune=plateau');
    });

    it('Given_AMaximumFee_When_TypedThenCleared_Then_TheFilterIsSentThenRemoved', async () => {
      await open();

      await choose('.search__max-fee', '12000');
      expect(lastSearch()).toMatchObject({ maxFeeXof: 12000 });
      await choose('.search__max-fee', '');
      expect(lastSearch()).not.toHaveProperty('maxFeeXof');
      await choose('.search__max-fee', '-5');
      expect(lastSearch()).not.toHaveProperty('maxFeeXof');
    });

    it('Given_AnEmptyRadius_When_Changed_Then_TheDefaultRadiusIsRestored', async () => {
      await open('/search?lat=5.3&lon=-4.1&radiusKm=12');

      await choose('.search__radius', '');

      expect(lastSearch()).toMatchObject({ radiusKm: 5 });
    });

    it('Given_AnActiveShortcut_When_ClickedAgain_Then_ItIsToggledOff', async () => {
      await open('/search?specialty=dentistry');

      const shortcut = Array.from(screen.el.querySelectorAll<HTMLButtonElement>('button.search__shortcut')).find((b) => b.textContent?.includes('Dentistry'));
      expect(shortcut?.getAttribute('aria-pressed')).toBe('true');
      shortcut?.click();
      await screen.settle();

      expect(TestBed.inject(Router).url).toBe('/search');
    });

    it('Given_ASearchWithFilters_When_ClearingThem_Then_TheAddressIsEmptied', async () => {
      await open('/search?q=zzz&commune=yopougon', { page: 1, pageSize: 20, totalCount: 0, items: [] });

      await screen.click('.search__clear-filters');

      expect(TestBed.inject(Router).url).toBe('/search');
    });

    it('Given_TheDistanceSortAndAPosition_When_StoppingTheSearchAroundMe_Then_TheSortFallsBackToAvailability', async () => {
      await open('/search?lat=5.3&lon=-4.1&sort=distance');
      expect((screen.el.querySelector('.search__sort option[value="distance"]') as HTMLOptionElement).disabled).toBe(false);

      await screen.click('.search__clear-position');

      expect(TestBed.inject(Router).url).toBe('/search');
    });

    it('Given_AFeeSortAndAPosition_When_StoppingTheSearchAroundMe_Then_TheSortIsKept', async () => {
      await open('/search?lat=5.3&lon=-4.1&sort=fee');

      await screen.click('.search__clear-position');

      expect(TestBed.inject(Router).url).toBe('/search?sort=fee');
    });

    it('Given_NoPosition_When_Displayed_Then_TheDistanceSortIsDisabled', async () => {
      await open();

      expect((screen.el.querySelector('.search__sort option[value="distance"]') as HTMLOptionElement).disabled).toBe(true);
    });

    it('Given_TheMaximumRadius_When_NoResult_Then_NoWideningIsProposed', async () => {
      await open('/search?lat=5.3&lon=-4.1&radiusKm=50', { page: 1, pageSize: 20, totalCount: 0, items: [] });

      expect(screen.el.querySelector('.search__widen')).toBeNull();
    });

    it('Given_APageAfterTheFirst_When_GoingBack_Then_ThePreviousPageIsSearched', async () => {
      await open('/search?page=2');

      await screen.click('button.search__previous');

      expect(TestBed.inject(Router).url).toBe('/search');
      expect(lastSearch()).toMatchObject({ page: 1 });
    });

    it('Given_AFailedSearch_When_Retrying_Then_TheSameCriteriaAreSearchedAgain', async () => {
      let fail = true;
      await open('/search?q=x', () => {
        if (fail) {
          throw problem(500, 'common.internal');
        }
        return PAGE;
      });
      fail = false;

      await screen.click('.search__retry');

      expect(searches()).toHaveLength(2);
      expect(screen.el.querySelectorAll('li.result-card')).toHaveLength(2);
    });

    it('Given_APositionFailureOtherThanARefusal_When_AroundMeIsChosen_Then_TheUnavailableMessageIsShown', async () => {
      geolocation.getCurrentPosition.mockImplementation((_ok: unknown, fail: (e: { code: number }) => void) => fail({ code: 2 }));
      await open();

      await screen.click('button.search__around');

      expect(screen.text('.search__position-error')).toContain(T.directory.search.positionUnavailable);
    });

    it('Given_APendingLocation_When_AroundMeIsChosen_Then_TheButtonShowsTheLocatingState', async () => {
      geolocation.getCurrentPosition.mockImplementation(() => undefined);
      await open();

      await screen.click('button.search__around');

      expect(screen.text('button.search__around')).toContain(T.directory.search.locating);
      expect((screen.el.querySelector('button.search__around') as HTMLButtonElement).disabled).toBe(true);
    });

    it('Given_ReducedDataOn_When_TurnedOff_Then_TheMapViewIsOfferedAgain', async () => {
      localStorage.setItem(REDUCED_DATA_KEY, 'true');
      await open();

      await screen.check('.search__reduced', false);

      expect(localStorage.getItem(REDUCED_DATA_KEY)).toBe('false');
      expect(screen.el.querySelector('button.search__view-map')).not.toBeNull();
    });

    it('Given_NativeSelectFilters_When_Rendered_Then_TheirLabelsAlwaysFloat', async () => {
      // Au rechargement, la première option (« Toutes les … ») est encore vide tant que les traductions ne sont pas chargées :
      // MatInput ne ferait pas flotter le libellé, qui chevaucherait la valeur affichée.
      await open();

      const fields = Array.from(screen.el.querySelectorAll('.search__filters mat-form-field')).filter((f) => f.querySelector('select'));

      expect(fields.length).toBeGreaterThan(0);
      for (const field of fields) {
        expect(field.classList.contains('mat-mdc-form-field-label-always-float')).toBe(true);
      }
    });

    it('Given_TheListView_When_Rendered_Then_OnlyTheListButtonIsMarkedAsTheActiveView', async () => {
      await open();

      const list = screen.el.querySelector('button.search__view-list') as HTMLElement;
      const map = screen.el.querySelector('button.search__view-map') as HTMLElement;

      expect(list.getAttribute('aria-pressed')).toBe('true');
      expect(list.classList.contains('mat-mdc-unelevated-button')).toBe(true);
      expect(map.getAttribute('aria-pressed')).toBe('false');
      expect(map.classList.contains('mat-mdc-outlined-button')).toBe(true);
    });

    it('Given_TheMapView_When_Rendered_Then_OnlyTheMapButtonIsMarkedAsTheActiveView', async () => {
      await open('/search?view=map');

      const list = screen.el.querySelector('button.search__view-list') as HTMLElement;
      const map = screen.el.querySelector('button.search__view-map') as HTMLElement;

      expect(map.getAttribute('aria-pressed')).toBe('true');
      expect(map.classList.contains('mat-mdc-unelevated-button')).toBe(true);
      expect(list.getAttribute('aria-pressed')).toBe('false');
      expect(list.classList.contains('mat-mdc-outlined-button')).toBe(true);
    });

    it('Given_TheMapViewIsOffered_When_Rendered_Then_TheButtonShowsItsTranslatedLabelNotItsKey', async () => {
      await open();

      const label = screen.text('button.search__view-map');

      expect(label).toContain(T.directory.search.map.label);
      expect(label).not.toContain('directory.search.map');
    });
  });

  describe('carte des résultats (D12, CT-14-025)', () => {
    it('Given_APageWithoutItems_When_TheMapIsRequested_Then_TheEmptyStateIsShown', async () => {
      await open('/search?view=map', { page: 1, pageSize: 20, totalCount: 0 } as PagedDirectoryEntries);

      expect(screen.el.querySelector('app-ui-map')).toBeNull();
      expect(screen.el.querySelector('.search__empty')).not.toBeNull();
    });

    it('Given_AllResultsLocated_When_TheMapIsShown_Then_NoMissingPositionNoteIsShown', async () => {
      await open('/search?view=map', { page: 1, pageSize: 20, totalCount: 1, items: [PAGE.items[0]] });

      expect(screen.el.querySelector('.search__map-note')).toBeNull();
    });

    it('Given_APreviewOpen_When_Closed_Then_ItDisappears', async () => {
      await open('/search?view=map');
      const map = harness.fixture.debugElement.query(By.directive(MapComponent)).componentInstance as MapComponent;
      map.markerSelect.emit('professional:p-1');
      await screen.settle();

      await screen.click('.search__preview-close');

      expect(screen.el.querySelector('.search__preview')).toBeNull();
    });

    it('Given_AMarkerOfAnUnknownResult_When_Touched_Then_NoPreviewIsShown', async () => {
      await open('/search?view=map');
      const map = harness.fixture.debugElement.query(By.directive(MapComponent)).componentInstance as MapComponent;

      map.markerSelect.emit('professional:unknown');
      await screen.settle();

      expect(screen.el.querySelector('.search__preview')).toBeNull();
    });

    it('Given_NoResultOnTheMapView_When_Displayed_Then_TheEmptyStateReplacesTheMap', async () => {
      await open('/search?view=map', { page: 1, pageSize: 20, totalCount: 0, items: [] });

      expect(screen.el.querySelector('app-ui-map')).toBeNull();
      expect(screen.el.querySelector('.search__empty')).not.toBeNull();
    });

    it('Given_ResultsWithoutSite_When_TheMapIsShown_Then_NoRecordIsRead', async () => {
      await open('/search?view=map', { page: 1, pageSize: 20, totalCount: 1, items: [{ id: 'p-9', kind: 'professional', displayName: 'Dr Sans site' }] });

      expect(api.paramsOf(getProfessionalPublicProfile)).toHaveLength(0);
      expect(screen.text('.search__map-note')).toContain('1 result(s) without a known position');
    });

    it('Given_TheMapView_When_Chosen_Then_MarkersAreDrawnOnlyForResultsWithAPosition', async () => {
      await open();

      await screen.click('button.search__view-map');

      expect(TestBed.inject(Router).url).toBe('/search?view=map');
      const map = harness.fixture.debugElement.query(By.directive(MapComponent)).componentInstance as MapComponent;
      expect(map.markers()).toEqual([{ id: 'professional:p-1', latitude: 5.3, longitude: -4.1, label: 'Dr Awa Kouassi' }]);
      expect(screen.text('.search__map-note')).toContain('1 result(s) without a known position');
    });

    it('Given_TheListView_When_Displayed_Then_NoMapIsCreatedAndNoRecordIsRead', async () => {
      await open();

      expect(screen.el.querySelector('app-ui-map')).toBeNull();
      expect(loads).toBe(0);
      expect(api.paramsOf(getProfessionalPublicProfile)).toHaveLength(0);
    });

    it('Given_AMarker_When_Touched_Then_APreviewWithALinkToTheRecordIsShown', async () => {
      await open('/search?view=map');
      const map = harness.fixture.debugElement.query(By.directive(MapComponent)).componentInstance as MapComponent;

      map.markerSelect.emit('professional:p-1');
      await screen.settle();

      expect(screen.text('.search__preview')).toContain('Dr Awa Kouassi');
      expect(screen.el.querySelector('a.search__preview-open')?.getAttribute('href')).toBe('/directory/professionals/p-1');
    });

    it('Given_TheUserPosition_When_TheMapIsShown_Then_ItIsGivenToTheMap', async () => {
      await open('/search?view=map&lat=5.35&lon=-4.02');

      const map = harness.fixture.debugElement.query(By.directive(MapComponent)).componentInstance as MapComponent;
      expect(map.userPosition()).toEqual({ latitude: 5.35, longitude: -4.02 });
    });
  });
});
