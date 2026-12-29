import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { PublicSite } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { LeafletLoader, MapComponent } from '@healthy/shared/map';

import { REDUCED_DATA_KEY } from '../../../core/reduced-data';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, T } from '../../../testing/translations';
import { DIRECTORY_CONFIG } from '../directory-config';
import { DirectoryReferentials } from '../directory-referentials';
import { SiteCardComponent } from './site-card.component';

@Component({ imports: [SiteCardComponent], template: `<hy-site-card [site]="site()" [establishmentLink]="link()" />` })
class HostComponent {
  link = signal(false);
  site = signal<PublicSite>({ id: 's-1', name: 'Cabinet A' });
}

describe('SiteCardComponent (US-023, US-024, US-025, D11, D12)', () => {
  let fixture: ComponentFixture<HostComponent>;
  let screen: ScreenHarness;
  let notifications: FakeNotifications;
  let writeText: ReturnType<typeof vi.fn>;
  let loads: number;

  const create = async (site: PublicSite, options: { mobile?: boolean; reduced?: boolean } = {}): Promise<void> => {
    notifications = new FakeNotifications();
    loads = 0;
    if (options.reduced) {
      localStorage.setItem(REDUCED_DATA_KEY, 'true');
    }
    vi.spyOn(navigator, 'userAgent', 'get').mockReturnValue(options.mobile ? 'Mozilla/5.0 (Linux; Android 14) Mobile' : 'Mozilla/5.0 (Windows NT 10.0)');
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        provideFakeNotifications(notifications),
        { provide: DIRECTORY_CONFIG, useValue: { directionsUrl: 'https://maps.test/?to={lat},{lon}', publicBaseUrl: 'https://patient.test' } },
        { provide: LeafletLoader, useValue: { load: () => { loads++; return Promise.reject(new Error('none')); } } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(DirectoryReferentials).communes.set([{ code: 'yopougon', label: 'Yopougon' }]);
    fixture = TestBed.createComponent(HostComponent);
    fixture.componentInstance.site.set(site);
    screen = new ScreenHarness(fixture);
    await screen.settle();
  };

  beforeEach(() => {
    writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
  });

  afterEach(() => {
    localStorage.removeItem(REDUCED_DATA_KEY);
    vi.restoreAllMocks();
  });

  it('Given_AnEstablishmentSite_When_TheLinkIsAsked_Then_TheEstablishmentNameLinksToItsProfile', async () => {
    await create({ id: 's-1', name: 'Cabinet A', establishmentId: 'e-1', establishmentName: 'Clinique B' });
    expect(screen.el.querySelector('.site-card__establishment a')).toBeNull();

    fixture.componentInstance.link.set(true);
    await screen.settle();

    const link = screen.el.querySelector('.site-card__establishment a');
    expect(link?.textContent?.trim()).toBe('Clinique B');
    expect(link?.getAttribute('href')).toBe('/directory/establishments/e-1');
  });

  it('Given_ASite_When_Rendered_Then_NameEstablishmentAddressLandmarkAndHoursAreShown', async () => {
    await create({
      id: 's-1', name: 'Cabinet A', establishmentName: 'Clinique B', commune: 'yopougon', addressLine: 'Rue 12',
      landmark: 'Près du marché', openingHours: { text: 'Lun-Ven 8h-17h' },
    });

    const text = screen.el.textContent ?? '';
    expect(text).toContain('Cabinet A');
    expect(text).toContain('Clinique B');
    expect(text).toContain('Yopougon');
    expect(text).toContain('Rue 12');
    expect(text).toContain('Près du marché');
    expect(text).toContain('Lun-Ven 8h-17h');
  });

  it('Given_HoursByDay_When_Rendered_Then_EachDayIsNamedOnItsLine', async () => {
    await create({ id: 's-1', name: 'Cabinet A', openingHours: { tuesday: ['08:00-17:00'], monday: '8h-12h', wednesday: ' ', closed: false } });

    const lines = Array.from(screen.el.querySelectorAll('.site-card__hours-line')).map((line) => line.textContent);
    expect(lines).toEqual(['Monday : 8h-12h', 'Tuesday : 08:00 – 17:00']);
  });

  it('Given_ASiteWithoutHoursOrAddress_When_Rendered_Then_NeutralMentionsAreShown', async () => {
    await create({ id: 's-1', name: 'Cabinet A' });

    expect(screen.text('.site-card__hours')).toContain(T.directory.common.noHours);
    expect(screen.text('.site-card__address')).toContain(T.directory.common.noAddress);
  });

  it('Given_APositionOnMobile_When_Rendered_Then_TheItineraryOpensTheMapsApplicationWithAGeoUri', async () => {
    await create({ id: 's-1', name: 'Cabinet A', location: { latitude: 5.3, longitude: -4.1 } }, { mobile: true });

    expect(screen.el.querySelector('a.site-card__itinerary')?.getAttribute('href')).toBe('geo:5.3,-4.1?q=5.3,-4.1(Cabinet%20A)');
  });

  it('Given_APositionOnDesktop_When_Rendered_Then_TheItineraryIsTheConfiguredOnlineMapLink', async () => {
    await create({ id: 's-1', name: 'Cabinet A', location: { latitude: 5.3, longitude: -4.1 } });

    const link = screen.el.querySelector('a.site-card__itinerary');
    expect(link?.getAttribute('href')).toBe('https://maps.test/?to=5.3,-4.1');
    expect(link?.getAttribute('target')).toBe('_blank');
    expect(link?.getAttribute('rel')).toContain('noopener');
  });

  it('Given_NoPosition_When_ChoosingTheItinerary_Then_AddressAndLandmarkAreCopiedWithAConfirmation', async () => {
    await create({ id: 's-1', name: 'Cabinet A', addressLine: 'Rue 12', landmark: 'Près du marché' });

    await screen.click('button.site-card__itinerary');

    expect(writeText).toHaveBeenCalledWith('Rue 12 - Près du marché');
    expect(notifications.summaries('success')).toEqual(['Address copied: Rue 12 - Près du marché']);
  });

  it('Given_NothingToCopy_When_ChoosingTheItinerary_Then_ANeutralMessageIsShown', async () => {
    await create({ id: 's-1', name: 'Cabinet A' });

    await screen.click('button.site-card__itinerary');

    expect(writeText).not.toHaveBeenCalled();
    expect(notifications.summaries('error')).toEqual([T.directory.common.itineraryNothing]);
  });

  it('Given_AClipboardFailure_When_CopyingTheAddress_Then_AnErrorIsShown', async () => {
    await create({ id: 's-1', name: 'Cabinet A', addressLine: 'Rue 12' });
    writeText.mockRejectedValue(new Error('denied'));

    await screen.click('button.site-card__itinerary');

    expect(notifications.summaries('error')).toEqual([T.directory.common.copyFailed]);
  });

  it('Given_APosition_When_Rendered_Then_TheSiteIsCenteredOnAMapWithOneMarker', async () => {
    await create({ id: 's-1', name: 'Cabinet A', location: { latitude: 5.3, longitude: -4.1 } });

    const map = fixture.debugElement.query(By.directive(MapComponent)).componentInstance as MapComponent;
    expect(map.markers()).toEqual([{ id: 's-1', latitude: 5.3, longitude: -4.1, label: 'Cabinet A' }]);
    expect(loads).toBe(1);
  });

  it('Given_ReducedData_When_Rendered_Then_NoMapIsCreatedAndNoTileCanBeRequested', async () => {
    await create({ id: 's-1', name: 'Cabinet A', location: { latitude: 5.3, longitude: -4.1 } }, { reduced: true });

    expect(fixture.debugElement.query(By.directive(MapComponent))).toBeNull();
    expect(loads).toBe(0);
    expect(screen.text('.site-card__map-disabled')).toContain(T.directory.common.mapDisabled);
  });

  it('Given_NoPosition_When_Rendered_Then_NoMapIsShown', async () => {
    await create({ id: 's-1', name: 'Cabinet A', addressLine: 'Rue 12' });

    expect(fixture.debugElement.query(By.directive(MapComponent))).toBeNull();
    expect(loads).toBe(0);
  });
});
