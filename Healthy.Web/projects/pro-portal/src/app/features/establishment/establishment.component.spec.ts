import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import {
  addSite,
  createEstablishment,
  Establishment,
  getEstablishment,
  listReferentials,
  listSites,
  listVerificationDocuments,
  Site,
  submitEstablishmentForVerification,
  updateEstablishment,
  uploadVerificationDocument,
} from '@healthy/shared/api';
import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';
import { ActiveEstablishmentService, EstablishmentNamesService, TokenRefreshService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { LeafletLoader, MapComponent } from '@healthy/shared/map';
import { By } from '@angular/platform-browser';

import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { problem } from '../../testing/problem';
import { EN, ERR } from '../../testing/translations';
import { EstablishmentComponent } from './establishment.component';
import { FakeNotifications, provideFakeNotifications } from '../../testing/notifications';

let notifications: FakeNotifications;

const ID = '11111111-1111-4111-8111-111111111111';

const establishment = (overrides: Partial<Establishment> = {}): Establishment => ({
  id: ID,
  name: 'Clinique du Plateau',
  kind: 'clinic',
  status: 'draft',
  ...overrides,
});

describe('EstablishmentComponent (US-008, US-009, D16)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<EstablishmentComponent>;
  let el: HTMLElement;
  let refreshUntil: ReturnType<typeof vi.fn>;
  let load: ReturnType<typeof vi.fn>;
  let keycloakEnabled = true;
  const memberships = signal<EstablishmentMembership[]>([]);
  const summaries = signal<{ id: string }[]>([]);
  const sessionLost = signal(false);

  const settle = async (): Promise<void> => {
    for (let i = 0; i < 3; i++) {
      await fixture.whenStable();
      fixture.detectChanges();
      await new Promise((resolve) => setTimeout(resolve, 0));
    }
  };

  const create = async (options: { active?: boolean; roles?: string[]; current?: Establishment; sites?: Site[] } = {}): Promise<void> => {
    sessionStorage.clear();
    keycloakEnabled = true;
    sessionLost.set(false);
    const { active = true, roles = ['establishment_admin'], current = establishment() } = options;
    memberships.set(active ? [{ id: ID, roles }] : []);
    summaries.set(active ? [{ id: ID }] : []);
    api = new FakeApi()
      .on(getEstablishment, () => current)
      .on(listSites, () => options.sites ?? [])
      .on(listVerificationDocuments, () => [])
      .on(listReferentials, (p: { kind: string }) =>
        p.kind === 'communes'
          ? [{ code: 'cocody', label: 'Cocody', active: true }]
          : p.kind === 'neighbourhoods'
            ? [
                { code: 'cocody-riviera', label: 'Riviera', parentCode: 'cocody' },
                { code: 'cocody-angre', label: 'Angré', parentCode: 'cocody' },
                { code: 'yopougon-sicogi', label: 'Sicogi', parentCode: 'yopougon' },
              ]
            : [],
      );
    refreshUntil = vi.fn(() => Promise.resolve(true));
    load = vi.fn(() => Promise.resolve());
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        { provide: LeafletLoader, useValue: { load: () => Promise.reject(new Error('no leaflet in tests')) } },
        { provide: TokenRefreshService, useValue: { refreshUntil } },
        { provide: EstablishmentNamesService, useValue: { load, summaries, nameOf: (id: string) => id } },
        { provide: AuthService, useValue: { isKeycloakEnabled: () => keycloakEnabled, establishments: memberships, sessionLost } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    if (active) {
      TestBed.inject(ActiveEstablishmentService).set(ID);
    }
    fixture = TestBed.createComponent(EstablishmentComponent);
    el = fixture.nativeElement as HTMLElement;
    await settle();
  };

  const fill = async (selector: string, value: string, event = 'input'): Promise<void> => {
    const control = el.querySelector(selector) as HTMLInputElement | HTMLSelectElement;
    control.value = value;
    control.dispatchEvent(new Event(event));
    await settle();
  };

  const submitForm = async (selector: string): Promise<void> => {
    (el.querySelector(selector) as HTMLFormElement).dispatchEvent(new Event('submit'));
    await settle();
  };

  /** Clique sur un bouton d'ouverture (formulaires affichés à la demande, RCT-12-14). */
  const click = async (selector: string): Promise<void> => {
    (el.querySelector(selector) as HTMLButtonElement).click();
    await settle();
  };

  /** Ouvre le formulaire de création (bouton « Créer un établissement »). */
  const openCreateForm = (): Promise<void> => click('.establishment__open-create');

  /** Ouvre le formulaire des informations (bouton « Modifier les informations »). */
  const openInfoForm = (): Promise<void> => click('.establishment__open-info');

  afterEach(() => sessionStorage.clear());

  describe('without an active establishment', () => {
    it('Given_MembershipsButNoChoice_When_Opened_Then_ThePromptToChooseIsShown', async () => {
      await create({ active: false });
      memberships.set([{ id: ID, roles: ['secretary'] }]);
      await settle();

      expect(el.querySelector('form.establishment__create')).toBeNull();
      expect(el.querySelector('.establishment__hint')?.textContent).toContain('selector');
    });
  });

  describe('creation', () => {
    it('Given_NoEstablishment_When_Opened_Then_TheCreationFormIsShownAndNameAndKindAreRequired', async () => {
      await create({ active: false });
      await openCreateForm();

      expect(el.querySelector('form.establishment__create')).not.toBeNull();
      await submitForm('form.establishment__create');
      expect(api.paramsOf(createEstablishment)).toHaveLength(0);
      expect(el.querySelectorAll('mat-error').length).toBe(2);
    });

    it('Given_AValidForm_When_Created_Then_TheClaimIsAwaitedThenTheEstablishmentBecomesActive', async () => {
      await create({ active: false });
      await openCreateForm();
      api.on(createEstablishment, () => establishment());
      await fill('form.establishment__create [formControlName="name"]', 'Clinique du Plateau');
      await fill('form.establishment__create select[formControlName="kind"]', 'clinic', 'change');

      await submitForm('form.establishment__create');

      const params = api.paramsOf(createEstablishment)[0] as { 'Idempotency-Key': string; body: unknown };
      expect(params['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
      expect(params.body).toMatchObject({ name: 'Clinique du Plateau', kind: 'clinic' });
      const isReady = refreshUntil.mock.calls[0][0] as (auth: { establishments: () => { id: string }[] }) => boolean;
      expect(isReady({ establishments: () => [{ id: ID }] })).toBe(true);
      expect(isReady({ establishments: () => [] })).toBe(false);
      expect(TestBed.inject(ActiveEstablishmentService).establishmentId()).toBe(ID);
      expect(load).toHaveBeenCalled();
      expect(notifications.summaries('success')).toEqual(['Establishment created.']);
    });

    it('Given_TheClaimNeverAppears_When_Created_Then_ACreationInProgressMessageIsShown', async () => {
      await create({ active: false });
      await openCreateForm();
      refreshUntil.mockResolvedValue(false);
      api.on(createEstablishment, () => establishment());
      await fill('form.establishment__create [formControlName="name"]', 'Clinique');
      await fill('form.establishment__create select[formControlName="kind"]', 'clinic', 'change');

      await submitForm('form.establishment__create');

      expect(el.querySelector('.establishment__pending')?.textContent).toContain('in progress');
      expect(TestBed.inject(ActiveEstablishmentService).establishmentId()).toBeNull();
    });

    it('Given_TheSessionIsClosedByTheCreation_When_Created_Then_NoReloadMessage', async () => {
      await create({ active: false });
      await openCreateForm();
      refreshUntil.mockImplementation(() => {
        sessionLost.set(true);
        return Promise.resolve(false);
      });
      api.on(createEstablishment, () => establishment());
      await fill('form.establishment__create [formControlName="name"]', 'Clinique');
      await fill('form.establishment__create select[formControlName="kind"]', 'clinic', 'change');

      await submitForm('form.establishment__create');

      expect(el.querySelector('.establishment__pending')).toBeNull();
    });

    it('Given_ARefusedCreation_When_ProblemReturned_Then_TheTranslatedMessageIsShown', async () => {
      await create({ active: false });
      await openCreateForm();
      api.on(createEstablishment, () => {
        throw problem(400, 'directory.invalid_name');
      });
      await fill('form.establishment__create [formControlName="name"]', 'X');
      await fill('form.establishment__create select[formControlName="kind"]', 'clinic', 'change');

      await submitForm('form.establishment__create');

      expect(el.querySelector('.establishment__error')?.textContent).toContain(ERR.directory.invalid_name);
      expect(notifications.summaries('error')[0]).toContain(ERR.directory.invalid_name);
      expect(notifications.summaries('success')).toEqual([]);
    });
  });

  describe('status and submission', () => {
    it('Given_ADraft_When_SubmittedWithoutSite_Then_TheMissingSiteCodeIsTranslated', async () => {
      await create();
      api.on(submitEstablishmentForVerification, () => {
        throw problem(400, 'directory.missing_site');
      });

      (el.querySelector('.establishment__submit') as HTMLButtonElement).click();
      await settle();

      expect(el.querySelector('.establishment__error')?.textContent).toContain(ERR.directory.missing_site);
    });

    it('Given_ADraft_When_Submitted_Then_TheStatusBecomesPending', async () => {
      await create();
      api.on(submitEstablishmentForVerification, () => establishment({ status: 'pending_verification' }));

      (el.querySelector('.establishment__submit') as HTMLButtonElement).click();
      await settle();

      expect(el.querySelector('.establishment__status')?.textContent).toContain('Pending');
      expect(el.querySelector('.establishment__submit')).toBeNull();
      expect(notifications.summaries('success')).toEqual(['Establishment submitted for verification.']);
    });

    it('Given_VerifiedWithoutPractitioner_When_Opened_Then_TheNotPublishedExplanationIsShown', async () => {
      await create({ current: establishment({ status: 'verified', publicationBlockers: ['no_verified_practitioner'] }) });

      expect(el.querySelector('.establishment__not-published')?.textContent).toContain('verified practitioner');
    });

    it('Given_VerifiedWithoutBlockers_When_Opened_Then_NoExplanationIsShown', async () => {
      await create({ current: establishment({ status: 'verified' }) });

      expect(el.querySelector('.establishment__not-published')).toBeNull();
    });

    it('Given_APendingVerification_When_Opened_Then_TheWaitingHintIsShown', async () => {
      await create({ current: establishment({ status: 'pending_verification' }) });

      expect(el.querySelector('.establishment__info')).not.toBeNull();
      expect(el.querySelector('.establishment__submit')).toBeNull();
    });

    it('Given_Published_When_Opened_Then_NoExplanationIsShown', async () => {
      await create({ current: establishment({ status: 'published' }) });

      expect(el.querySelector('.establishment__not-published')).toBeNull();
      expect(el.querySelector('.establishment__status')?.textContent).toContain('Published');
    });

    it('Given_ARejectedEstablishment_When_Opened_Then_TheReasonIsInADangerBannerAndResubmissionIsOffered', async () => {
      await create({ current: establishment({ status: 'rejected', rejectionReason: 'Autorisation périmée' }) });

      expect(el.querySelector('.establishment__rejection')?.textContent).toContain('Autorisation périmée');
      expect(el.querySelector('.establishment__submit')).not.toBeNull();
    });

    it('Given_AnEstablishmentEdit_When_Saved_Then_UpdateIsCalledWithTheForm', async () => {
      await create();
      await openInfoForm();
      api.on(updateEstablishment, () => establishment({ name: 'Nouveau nom' }));
      await fill('form.establishment__info-form [formControlName="name"]', 'Nouveau nom');

      await submitForm('form.establishment__info-form');

      expect(api.paramsOf(updateEstablishment)[0]).toMatchObject({ establishmentId: ID, body: { name: 'Nouveau nom', kind: 'clinic' } });
      expect(notifications.summaries('success')).toEqual(['Establishment information saved.']);
    });

    it('Given_AnEmptyName_When_InfoSaved_Then_BlockedLocally', async () => {
      await create();
      await openInfoForm();
      await fill('form.establishment__info-form [formControlName="name"]', '');

      await submitForm('form.establishment__info-form');

      expect(api.paramsOf(updateEstablishment)).toHaveLength(0);
    });

    it('Given_AnActiveEstablishmentThatFailsToLoad_When_Opened_Then_TheErrorIsShown', async () => {
      await create();
      api.on(getEstablishment, () => {
        throw problem(404, 'directory.establishment_not_found');
      });
      TestBed.inject(ActiveEstablishmentService).set(null);
      TestBed.inject(ActiveEstablishmentService).set(ID);
      await settle();

      expect(el.querySelector('.establishment__error')?.textContent).toContain(ERR.directory.establishment_not_found);
    });
  });

  describe('sites', () => {
    /** Ouvre le formulaire d'ajout (bouton « Ajouter un site ») s'il est fermé. */
    const openSiteForm = async (): Promise<void> => {
      if (!el.querySelector('form.establishment__site')) {
        (el.querySelector('.establishment__open-site') as HTMLButtonElement).click();
        await settle();
      }
    };

    const fillSite = async (values: Record<string, string>): Promise<void> => {
      await openSiteForm();
      for (const [name, value] of Object.entries(values)) {
        await fill(`form.establishment__site [formControlName="${name}"]`, value, name === 'communeCode' ? 'change' : 'input');
      }
    };

    /** Champs qui rendent un site complet (RG-012) en plus du nom et de la commune. */
    const COMPLETE = { landmark: 'Face à la pharmacie', openingHours: 'Lun-Ven 8h-17h' };

    describe('quartiers et carte (D7, D12)', () => {
      afterEach(() => vi.unstubAllGlobals());

      const siteMap = (): MapComponent => fixture.debugElement.query(By.directive(MapComponent)).componentInstance as MapComponent;
      const neighbourhoodOptions = (): string[] =>
        Array.from(el.querySelectorAll('form.establishment__site select[formControlName="neighbourhoodCode"] option')).map((o) => o.textContent?.trim() ?? '');

      it('Given_NoCommune_When_TheSiteFormOpens_Then_NoNeighbourhoodIsOffered', async () => {
        await create();
        await openSiteForm();

        expect(el.querySelector('select[formControlName="neighbourhoodCode"]')).toBeNull();
      });

      it('Given_ACommune_When_Chosen_Then_OnlyItsNeighbourhoodsAreOffered', async () => {
        await create();

        await fillSite({ communeCode: 'cocody' });

        expect(neighbourhoodOptions()).toEqual(['No neighbourhood', 'Riviera', 'Angré']);
      });

      it('Given_AChosenNeighbourhood_When_TheSiteIsAdded_Then_ItsCodeIsSent', async () => {
        await create();
        api.on(addSite, () => ({ id: 's1', complete: true }));

        await fillSite({ name: 'Siège', communeCode: 'cocody', ...COMPLETE });
        await fill('select[formControlName="neighbourhoodCode"]', 'cocody-riviera', 'change');
        await submitForm('form.establishment__site');

        expect(api.paramsOf(addSite)[0]).toMatchObject({ body: { communeCode: 'cocody', neighbourhoodCode: 'cocody-riviera' } });
      });

      it('Given_NoNeighbourhood_When_TheSiteIsAdded_Then_NoCodeIsSent', async () => {
        await create();
        api.on(addSite, () => ({ id: 's1', complete: true }));

        await fillSite({ name: 'Siège', communeCode: 'cocody', ...COMPLETE });
        await submitForm('form.establishment__site');

        expect((api.paramsOf(addSite)[0] as { body: Record<string, unknown> }).body['neighbourhoodCode']).toBeUndefined();
      });

      it('Given_AChosenNeighbourhood_When_TheCommuneChanges_Then_TheNeighbourhoodIsReset', async () => {
        await create();
        await fillSite({ communeCode: 'cocody' });
        await fill('select[formControlName="neighbourhoodCode"]', 'cocody-riviera', 'change');

        await fill('select[formControlName="communeCode"]', '', 'change');
        expect(el.querySelector('select[formControlName="neighbourhoodCode"]')).toBeNull();
        await fill('select[formControlName="communeCode"]', 'cocody', 'change');

        expect((el.querySelector('select[formControlName="neighbourhoodCode"]') as HTMLSelectElement).value).toBe('');
      });

      it('Given_ASiteWithANeighbourhood_When_Listed_Then_ItsLabelIsShown', async () => {
        await create({ sites: [{ id: 's1', name: 'Siège', commune: 'cocody', neighbourhood: 'cocody-riviera', landmark: 'x', complete: true }] });

        expect(el.querySelector('.establishment__site-neighbourhood')?.textContent).toContain('Riviera');
      });

      it('Given_AnUnknownNeighbourhoodCode_When_Listed_Then_TheCodeIsShown', async () => {
        await create({ sites: [{ id: 's1', name: 'Siège', commune: 'cocody', neighbourhood: 'inconnu', landmark: 'x', complete: true }] });

        expect(el.querySelector('.establishment__site-neighbourhood')?.textContent).toContain('inconnu');
      });

      it('Given_AClickOnTheMap_When_Picked_Then_LatitudeAndLongitudeAreFilledWithSixDecimals', async () => {
        await create();
        await openSiteForm();

        siteMap().pick.emit({ latitude: 5.3512345678, longitude: -4.0123456789 });
        await settle();

        expect((el.querySelector('[formControlName="latitude"]') as HTMLInputElement).value).toBe('5.351235');
        expect((el.querySelector('[formControlName="longitude"]') as HTMLInputElement).value).toBe('-4.012346');
      });

      it('Given_APickedPoint_When_TheSiteIsAdded_Then_TheLocationIsSent', async () => {
        await create();
        api.on(addSite, () => ({ id: 's1', complete: true }));
        await fillSite({ name: 'Siège', communeCode: 'cocody', ...COMPLETE });

        siteMap().pick.emit({ latitude: 5.35, longitude: -4.01 });
        await settle();
        await submitForm('form.establishment__site');

        expect(api.paramsOf(addSite)[0]).toMatchObject({ body: { location: { latitude: 5.35, longitude: -4.01 } } });
      });

      it('Given_TypedCoordinates_When_Valid_Then_TheMapMarksThem', async () => {
        await create();
        await fillSite({ latitude: '5.36', longitude: '-4.02' });

        expect(siteMap().selected()).toEqual({ latitude: 5.36, longitude: -4.02 });
        expect(siteMap().pickable()).toBe(true);
      });

      it.each([
        [{ latitude: '5.36', longitude: '' }],
        [{ latitude: '95', longitude: '-4' }],
        [{ latitude: 'abc', longitude: '-4' }],
        [{ latitude: '', longitude: '' }],
      ])('Given_IncompleteOrInvalidCoordinates_When_Typed_Then_NoPointIsMarked (%j)', async (values) => {
        await create();
        await fillSite(values);

        expect(siteMap().selected()).toBeNull();
      });

      it('Given_TheBrowserPosition_When_UseMyPosition_Then_TheMapMarksIt', async () => {
        await create();
        await openSiteForm();
        vi.stubGlobal('navigator', {
          geolocation: {
            getCurrentPosition: (ok: (p: { coords: { latitude: number; longitude: number } }) => void) => ok({ coords: { latitude: 5.36, longitude: -4.01 } }),
          },
        });

        (el.querySelector('.establishment__use-position') as HTMLButtonElement).click();
        await settle();

        expect(siteMap().selected()).toEqual({ latitude: 5.36, longitude: -4.01 });
      });

      it('Given_ASiteFormClosed_When_TheCardIsShown_Then_NoMapIsCreated', async () => {
        await create();

        expect(el.querySelector('app-ui-map')).toBeNull();
      });
    });

    it('Given_AnEstablishment_When_Opened_Then_TheSiteFormIsHiddenUntilAddASiteIsClicked', async () => {
      // RCT-12-09 : le formulaire n'apparaît qu'à la demande, sous la liste des sites enregistrés.
      await create();

      expect(el.querySelector('form.establishment__site')).toBeNull();
      (el.querySelector('.establishment__open-site') as HTMLButtonElement).click();
      await settle();

      expect(el.querySelector('form.establishment__site')).not.toBeNull();
      expect(el.querySelector('.establishment__open-site')).toBeNull();
    });

    it('Given_AnOpenSiteForm_When_Cancelled_Then_ItIsHiddenAndCleared', async () => {
      await create();
      await fillSite({ name: 'Siège' });

      (el.querySelector('.establishment__cancel-site') as HTMLButtonElement).click();
      await settle();

      expect(el.querySelector('form.establishment__site')).toBeNull();
      await openSiteForm();
      expect((el.querySelector('form.establishment__site [formControlName="name"]') as HTMLInputElement).value).toBe('');
    });

    it('Given_ACommuneALandmarkAndHoursWithoutPosition_When_SiteAdded_Then_AcceptedTheFormClosedAndTheListReloaded', async () => {
      // CT-12-006 : site sans position avec commune et point de repère accepté ; les horaires complètent le site (RG-012, RCT-12-10).
      await create();
      api.on(addSite, () => ({ id: 's1', name: 'Siège', commune: 'cocody', complete: true }));
      api.on(listSites, () => [{ id: 's1', name: 'Siège', commune: 'cocody', landmark: COMPLETE.landmark, complete: true }]);

      await fillSite({ name: 'Siège', communeCode: 'cocody', ...COMPLETE });
      await submitForm('form.establishment__site');

      const params = api.paramsOf(addSite)[0] as { establishmentId: string; 'Idempotency-Key': string; body: Record<string, unknown> };
      expect(params.establishmentId).toBe(ID);
      expect(params['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
      expect(params.body).toMatchObject({ name: 'Siège', communeCode: 'cocody', landmark: COMPLETE.landmark });
      expect(params.body['location']).toBeUndefined();
      expect(notifications.summaries('success')).toEqual(['Site added.']);
      expect(el.querySelector('form.establishment__site')).toBeNull();
      expect(el.querySelector('.establishment__site-name')?.textContent).toContain('Siège');
    });

    it('Given_NoAddressNorLandmark_When_SiteAdded_Then_BlockedWithAMessage', async () => {
      // RCT-12-10 : un site sans adresse ni point de repère ne permettrait pas de soumettre l'établissement.
      await create();

      await fillSite({ name: 'Siège', communeCode: 'cocody', openingHours: COMPLETE.openingHours });
      await submitForm('form.establishment__site');

      expect(api.paramsOf(addSite)).toHaveLength(0);
      expect(el.querySelector('.establishment__site-error')?.textContent).toContain('address or a landmark');
    });

    it('Given_AnAddressInsteadOfALandmark_When_SiteAdded_Then_Accepted', async () => {
      await create();
      api.on(addSite, () => ({ id: 's1', complete: true }));

      await fillSite({ name: 'Siège', communeCode: 'cocody', addressLine: 'Rue des Jardins', openingHours: COMPLETE.openingHours });
      await submitForm('form.establishment__site');

      expect(api.paramsOf(addSite)[0]).toMatchObject({ body: { addressLine: 'Rue des Jardins' } });
    });

    it('Given_NoOpeningHours_When_SiteAdded_Then_BlockedAndTheFieldIsRequired', async () => {
      await create();

      await fillSite({ name: 'Siège', communeCode: 'cocody', landmark: COMPLETE.landmark });
      await submitForm('form.establishment__site');

      expect(api.paramsOf(addSite)).toHaveLength(0);
      expect(el.querySelector('[formControlName="openingHours"]')?.hasAttribute('required')).toBe(true);
    });

    it('Given_OpeningHoursMadeOfSpaces_When_SiteAdded_Then_Blocked', async () => {
      await create();

      await fillSite({ name: 'Siège', communeCode: 'cocody', landmark: COMPLETE.landmark, openingHours: '   ' });
      await submitForm('form.establishment__site');

      expect(api.paramsOf(addSite)).toHaveLength(0);
    });

    it('Given_SavedSites_When_Opened_Then_EachSiteShowsAllItsInformationInBold', async () => {
      // RCT-12-09 : nom, commune (libellé), adresse, point de repère, position et horaires du site enregistré.
      await create();
      api.on(listSites, () => [
        {
          id: 's1',
          name: 'Siège',
          commune: 'cocody',
          addressLine: 'Rue des Jardins',
          landmark: 'Face à la pharmacie',
          location: { latitude: 5.36, longitude: -4.01 },
          openingHours: { text: 'Lun-Ven 8h-17h' },
          complete: true,
        },
      ]);
      TestBed.inject(ActiveEstablishmentService).set(null);
      TestBed.inject(ActiveEstablishmentService).set(ID);
      await settle();

      const site = el.querySelector('.establishment__site-item') as HTMLElement;
      expect(site.querySelector('.establishment__site-name')?.textContent).toContain('Siège');
      const values = [...site.querySelectorAll('dd')].map((dd) => dd.textContent?.trim());
      expect(values).toEqual(['Cocody', 'Rue des Jardins', 'Face à la pharmacie', '5.36, -4.01', 'Lun-Ven 8h-17h']);
      expect(getComputedStyle(site.querySelector('dd') as HTMLElement).fontWeight).toBe(getComputedStyle(site.querySelector('.establishment__site-name') as HTMLElement).fontWeight);
      expect(site.querySelector('.establishment__site-incomplete')).toBeNull();
    });

    it('Given_OpeningHoursByDayAndAnUnknownCommune_When_Opened_Then_TheDaysAreNamedInOrder', async () => {
      await create();
      api.on(listSites, () => [{ id: 's1', name: 'Annexe', commune: 'yopougon', openingHours: { friday: ['08:00-17:00'], monday: ['08:00-12:00'], garde: '24 h' }, complete: true }]);
      TestBed.inject(ActiveEstablishmentService).set(null);
      TestBed.inject(ActiveEstablishmentService).set(ID);
      await settle();

      expect(el.querySelector('.establishment__site-item dd')?.textContent?.trim()).toBe('yopougon');
      const lines = [...el.querySelectorAll('.establishment__site-hours')].map((line) => line.textContent);
      expect(lines).toEqual(['Monday : 08:00 – 12:00', 'Friday : 08:00 – 17:00', 'garde : 24 h']);
    });

    it('Given_AnIncompleteSavedSite_When_Opened_Then_ItIsFlaggedWithWhatASubmissionNeeds', async () => {
      // RCT-12-10 : sites enregistrés avant cette correction avec la commune seule.
      await create();
      api.on(listSites, () => [{ id: 's1', name: 'Site 2', commune: 'cocody', complete: false }]);
      TestBed.inject(ActiveEstablishmentService).set(null);
      TestBed.inject(ActiveEstablishmentService).set(ID);
      await settle();

      expect(el.querySelector('.establishment__site-incomplete')?.textContent).toContain('Incomplete site');
    });

    it('Given_ASiteWithoutCommune_When_Added_Then_Blocked', async () => {
      await create();

      await fillSite({ name: 'Siège' });
      await submitForm('form.establishment__site');

      expect(api.paramsOf(addSite)).toHaveLength(0);
    });

    it('Given_OpeningHours_When_SiteAdded_Then_TheyAreSentAsAnObject', async () => {
      await create();
      api.on(addSite, () => ({ id: 's1' }));

      await fillSite({ name: 'Siège', communeCode: 'cocody', ...COMPLETE });
      await submitForm('form.establishment__site');

      expect(api.paramsOf(addSite)[0]).toMatchObject({ body: { openingHours: { text: 'Lun-Ven 8h-17h' } } });
    });

    it('Given_OnlyALatitude_When_SiteAdded_Then_BlockedUntilTheLongitudeIsGiven', async () => {
      await create();
      api.on(addSite, () => ({ id: 's1' }));

      await fillSite({ name: 'Siège', communeCode: 'cocody', ...COMPLETE, latitude: '5.35' });
      await submitForm('form.establishment__site');
      expect(api.paramsOf(addSite)).toHaveLength(0);
      expect(el.querySelector('.establishment__position-error')).not.toBeNull();

      await fillSite({ longitude: '-4.0' });
      await submitForm('form.establishment__site');
      expect(api.paramsOf(addSite)[0]).toMatchObject({ body: { location: { latitude: 5.35, longitude: -4 } } });
    });

    it('Given_AnOutOfRangeLatitude_When_SiteAdded_Then_Blocked', async () => {
      await create();

      await fillSite({ name: 'Siège', communeCode: 'cocody', ...COMPLETE, latitude: '95', longitude: '-4' });
      await submitForm('form.establishment__site');

      expect(api.paramsOf(addSite)).toHaveLength(0);
    });

    it('Given_TheBrowserPosition_When_UseMyPosition_Then_LatitudeAndLongitudeAreFilled', async () => {
      await create();
      await openSiteForm();
      vi.stubGlobal('navigator', {
        geolocation: {
          getCurrentPosition: (ok: (p: { coords: { latitude: number; longitude: number } }) => void) =>
            ok({ coords: { latitude: 5.36, longitude: -4.01 } }),
        },
      });

      (el.querySelector('.establishment__use-position') as HTMLButtonElement).click();
      await settle();

      expect((el.querySelector('[formControlName="latitude"]') as HTMLInputElement).value).toBe('5.36');
      expect((el.querySelector('[formControlName="longitude"]') as HTMLInputElement).value).toBe('-4.01');
      vi.unstubAllGlobals();
    });

    it('Given_APositionRefusedByTheBrowser_When_UseMyPosition_Then_AMessageInvitesToTypeCoordinates', async () => {
      await create();
      await openSiteForm();
      vi.stubGlobal('navigator', {
        geolocation: { getCurrentPosition: (_ok: unknown, fail: () => void) => fail() },
      });

      (el.querySelector('.establishment__use-position') as HTMLButtonElement).click();
      await settle();

      expect(el.querySelector('.establishment__position-error')?.textContent).toContain('latitude and longitude');
      vi.unstubAllGlobals();
    });

    it('Given_NoGeolocationApi_When_UseMyPosition_Then_AMessageIsShown', async () => {
      await create();
      await openSiteForm();
      vi.stubGlobal('navigator', {});

      (el.querySelector('.establishment__use-position') as HTMLButtonElement).click();
      await settle();

      expect(el.querySelector('.establishment__position-error')).not.toBeNull();
      vi.unstubAllGlobals();
    });

    it('Given_ARefusedSite_When_ProblemReturned_Then_TheTranslatedMessageIsShown', async () => {
      await create();
      api.on(addSite, () => {
        throw problem(400, 'directory.invalid_site');
      });

      await fillSite({ name: 'Siège', communeCode: 'cocody', ...COMPLETE });
      await submitForm('form.establishment__site');

      expect(el.querySelector('.establishment__error')?.textContent).toContain(ERR.directory.invalid_site);
      // Le formulaire reste ouvert avec la saisie pour la corriger.
      expect(el.querySelector('form.establishment__site')).not.toBeNull();
    });
  });

  describe('authorisation document', () => {
    const upload = async (file: File): Promise<void> => {
      const input = el.querySelector('input[type=file].establishment__authorisation') as HTMLInputElement;
      Object.defineProperty(input, 'files', { value: [file], configurable: true });
      input.dispatchEvent(new Event('change'));
      await settle();
    };

    it('Given_AnEstablishment_When_Opened_Then_TheAuthorisationIsMarkedRequired', async () => {
      await create();

      const input = el.querySelector('input[type=file].establishment__authorisation') as HTMLInputElement;
      expect(el.querySelector('.establishment__authorisation-title .hy-required-marker')?.textContent?.trim()).toBe('*');
      expect(input.getAttribute('aria-required')).toBe('true');
      expect(input.getAttribute('aria-label')).toContain('(required)');
    });

    it('Given_AWrongType_When_Picked_Then_RefusedBeforeSending', async () => {
      await create();

      await upload(new File(['x'], 'a.zip', { type: 'application/zip' }));

      expect(api.paramsOf(uploadVerificationDocument)).toHaveLength(0);
      expect(el.querySelector('.establishment__error')?.textContent).toContain('PDF, JPEG or PNG');
      expect(notifications.summaries('error')).toHaveLength(1);
    });

    it('Given_ATooLargeFile_When_Picked_Then_RefusedBeforeSending', async () => {
      await create();
      const big = new File(['x'], 'big.pdf', { type: 'application/pdf' });
      Object.defineProperty(big, 'size', { value: 11 * 1024 * 1024 });

      await upload(big);

      expect(api.paramsOf(uploadVerificationDocument)).toHaveLength(0);
      expect(el.querySelector('.establishment__error')?.textContent).toContain('10 MB');
    });

    it('Given_NoFileSelected_When_Changed_Then_NothingHappens', async () => {
      await create();
      const input = el.querySelector('input[type=file].establishment__authorisation') as HTMLInputElement;
      input.dispatchEvent(new Event('change'));
      await settle();

      expect(api.paramsOf(uploadVerificationDocument)).toHaveLength(0);
    });

    it('Given_AClinic_When_APdfIsPicked_Then_UploadedAsEstablishmentAuthorisation', async () => {
      await create();
      api.on(uploadVerificationDocument, () => ({ id: 'd1', kind: 'establishment_authorisation' }));

      await upload(new File(['%PDF'], 'autorisation.pdf', { type: 'application/pdf' }));

      expect(api.paramsOf(uploadVerificationDocument)[0]).toMatchObject({
        body: { subjectId: ID, kind: 'establishment_authorisation' },
      });
      expect(notifications.summaries('success')).toEqual(['Authorisation uploaded.']);
    });

    it('Given_APractice_When_APdfIsPicked_Then_UploadedAsEstablishmentAuthorisation', async () => {
      // RCT-12-08 : `practice_authorisation` est une pièce de professionnel ; pour un cabinet, Compliance cherchait un professionnel
      // portant l'identifiant de l'établissement et répondait 404. Seul `establishment_authorisation` désigne un établissement.
      await create({ current: establishment({ kind: 'practice' }) });
      api.on(uploadVerificationDocument, () => ({ id: 'd1', kind: 'establishment_authorisation' }));

      await upload(new File(['%PDF'], 'autorisation.pdf', { type: 'application/pdf' }));

      expect(api.paramsOf(uploadVerificationDocument)[0]).toMatchObject({ body: { subjectId: ID, kind: 'establishment_authorisation' } });
    });

    it('Given_UploadedDocuments_When_Opened_Then_TheyAreListed', async () => {
      await create();
      api.on(listVerificationDocuments, () => [{ id: 'd1', kind: 'establishment_authorisation', fileName: 'aut.pdf' }]);
      TestBed.inject(ActiveEstablishmentService).set(null);
      TestBed.inject(ActiveEstablishmentService).set(ID);
      await settle();

      expect(el.querySelector('.establishment__documents')?.textContent).toContain('aut.pdf');
    });
  });

  describe('on-demand forms (RCT-12-14)', () => {
    const infoText = (): string => el.querySelector('.establishment__info-summary')?.textContent ?? '';
    const infoName = (): HTMLInputElement => el.querySelector('form.establishment__info-form [formControlName="name"]') as HTMLInputElement;
    const createName = (): HTMLInputElement => el.querySelector('form.establishment__create [formControlName="name"]') as HTMLInputElement;

    describe('creation', () => {
      it('Given_NoEstablishment_When_Opened_Then_AMessageAndACreateButtonReplaceTheForm', async () => {
        await create({ active: false });

        expect(el.querySelector('form.establishment__create')).toBeNull();
        expect(el.querySelector('.establishment__hint')?.textContent).toContain('do not have an establishment');
        expect(el.querySelector('.establishment__open-create')?.textContent).toContain('Create an establishment');
      });

      it('Given_TheCreateButton_When_Clicked_Then_TheEmptyFormIsShownTheButtonIsHiddenAndTheFirstFieldFocused', async () => {
        await create({ active: false });

        await openCreateForm();

        expect(createName().value).toBe('');
        expect(el.querySelector('.establishment__open-create')).toBeNull();
        expect(document.activeElement).toBe(createName());
      });

      it('Given_AnOpenCreationForm_When_Cancelled_Then_TheInputIsDiscardedAndTheFocusGoesBackToTheButton', async () => {
        await create({ active: false });
        await openCreateForm();
        await fill('form.establishment__create [formControlName="name"]', 'Clinique');
        await fill('form.establishment__create select[formControlName="kind"]', 'clinic', 'change');
        await submitForm('form.establishment__create');
        await fill('form.establishment__create [formControlName="name"]', '');
        await submitForm('form.establishment__create');
        expect(el.querySelector('mat-error')).not.toBeNull();

        await click('.establishment__cancel-create');

        expect(el.querySelector('form.establishment__create')).toBeNull();
        expect(document.activeElement).toBe(el.querySelector('.establishment__open-create'));
        await openCreateForm();
        expect(createName().value).toBe('');
        expect((el.querySelector('form.establishment__create select[formControlName="kind"]') as HTMLSelectElement).value).toBe('');
        expect(el.querySelector('mat-error')).toBeNull();
      });

      it('Given_ARefusedCreation_When_ProblemReturned_Then_TheFormStaysOpenWithTheInput', async () => {
        await create({ active: false });
        await openCreateForm();
        api.on(createEstablishment, () => {
          throw problem(400, 'directory.invalid_name');
        });
        await fill('form.establishment__create [formControlName="name"]', 'X');
        await fill('form.establishment__create select[formControlName="kind"]', 'clinic', 'change');

        await submitForm('form.establishment__create');

        expect(createName().value).toBe('X');
        expect(el.querySelector('.establishment__error')).not.toBeNull();
      });

      it('Given_ACreationAcceptedByTheServer_When_TheClaimNeverAppears_Then_TheFormIsClosedAndTheWaitingMessageShown', async () => {
        await create({ active: false });
        await openCreateForm();
        refreshUntil.mockResolvedValue(false);
        api.on(createEstablishment, () => establishment());
        await fill('form.establishment__create [formControlName="name"]', 'Clinique');
        await fill('form.establishment__create select[formControlName="kind"]', 'clinic', 'change');

        await submitForm('form.establishment__create');

        expect(el.querySelector('form.establishment__create')).toBeNull();
        expect(el.querySelector('.establishment__pending')).not.toBeNull();
      });
    });

    describe('information', () => {
      it('Given_AnEstablishment_When_Opened_Then_TheInformationIsReadWithoutInputAndAnEditButton', async () => {
        await create({ current: establishment({ legalId: 'CI-ABJ-2020', phone: '+2250700000000' }) });

        expect(el.querySelector('form.establishment__info-form')).toBeNull();
        expect(el.querySelector('form.establishment__info-form [formControlName]')).toBeNull();
        expect(infoText()).toContain('Clinique du Plateau');
        expect(infoText()).toContain('Clinic');
        expect(infoText()).toContain('CI-ABJ-2020');
        expect(infoText()).toContain('+2250700000000');
        expect(el.querySelector('.establishment__open-info')?.textContent).toContain('Edit the information');
      });

      it('Given_EmptyOptionalValues_When_Opened_Then_ALabelReplacesThem', async () => {
        await create();

        expect(infoText().match(/Not provided/g)).toHaveLength(2);
      });

      it('Given_TheEditButton_When_Clicked_Then_ThePrefilledFormReplacesTheReadingAndTheButtonIsHidden', async () => {
        await create();

        await openInfoForm();

        expect(infoName().value).toBe('Clinique du Plateau');
        expect(el.querySelector('.establishment__info-summary')).toBeNull();
        expect(el.querySelector('.establishment__open-info')).toBeNull();
        expect(document.activeElement).toBe(infoName());
      });

      it('Given_AnOpenInfoForm_When_Cancelled_Then_TheInputIsDiscardedAndTheFocusGoesBackToTheButton', async () => {
        await create();
        await openInfoForm();
        await fill('form.establishment__info-form [formControlName="name"]', 'Autre nom');

        await click('.establishment__cancel-info');

        expect(el.querySelector('form.establishment__info-form')).toBeNull();
        expect(infoText()).toContain('Clinique du Plateau');
        expect(document.activeElement).toBe(el.querySelector('.establishment__open-info'));
        expect(api.paramsOf(updateEstablishment)).toHaveLength(0);
        await openInfoForm();
        expect(infoName().value).toBe('Clinique du Plateau');
      });

      it('Given_AValidEdit_When_Saved_Then_TheFormIsClosedAndTheReadingShowsTheNewValues', async () => {
        await create();
        await openInfoForm();
        api.on(updateEstablishment, () => establishment({ name: 'Nouveau nom', phone: '+2250100000000' }));
        await fill('form.establishment__info-form [formControlName="name"]', 'Nouveau nom');

        await submitForm('form.establishment__info-form');

        expect(el.querySelector('form.establishment__info-form')).toBeNull();
        expect(infoText()).toContain('Nouveau nom');
        expect(infoText()).toContain('+2250100000000');
        expect(notifications.summaries('success')).toEqual(['Establishment information saved.']);
      });

      it('Given_AServerError_When_InfoSaved_Then_TheFormStaysOpenWithTheInput', async () => {
        await create();
        await openInfoForm();
        api.on(updateEstablishment, () => {
          throw problem(400, 'directory.invalid_name');
        });
        await fill('form.establishment__info-form [formControlName="name"]', 'Autre nom');

        await submitForm('form.establishment__info-form');

        expect(infoName().value).toBe('Autre nom');
        expect(el.querySelector('.establishment__error')?.textContent).toContain(ERR.directory.invalid_name);
      });

      it('Given_AnEmptyName_When_InfoSaved_Then_TheFormStaysOpen', async () => {
        await create();
        await openInfoForm();
        await fill('form.establishment__info-form [formControlName="name"]', '');

        await submitForm('form.establishment__info-form');

        expect(el.querySelector('form.establishment__info-form')).not.toBeNull();
      });
    });

    describe('one form at a time', () => {
      it('Given_AnOpenInfoForm_When_TheSiteFormIsOpened_Then_TheInfoFormIsClosedWithoutSaving', async () => {
        await create();
        await openInfoForm();
        await fill('form.establishment__info-form [formControlName="name"]', 'Autre nom');

        await click('.establishment__open-site');

        expect(el.querySelector('form.establishment__info-form')).toBeNull();
        expect(el.querySelector('form.establishment__site')).not.toBeNull();
        expect(infoText()).toContain('Clinique du Plateau');
        expect(api.paramsOf(updateEstablishment)).toHaveLength(0);
        expect(document.activeElement).toBe(el.querySelector('form.establishment__site [formControlName="name"]'));
      });

      it('Given_AnOpenSiteForm_When_TheInfoFormIsOpened_Then_TheSiteFormIsClosedAndCleared', async () => {
        await create();
        await click('.establishment__open-site');
        await fill('form.establishment__site [formControlName="name"]', 'Siège');

        await openInfoForm();

        expect(el.querySelector('form.establishment__site')).toBeNull();
        expect(el.querySelector('.establishment__open-site')).not.toBeNull();
        expect(infoName().value).toBe('Clinique du Plateau');
        await click('.establishment__open-site');
        expect((el.querySelector('form.establishment__site [formControlName="name"]') as HTMLInputElement).value).toBe('');
      });

      it('Given_AnOpenInfoForm_When_TheActiveEstablishmentIsReloaded_Then_NoFormStaysOpen', async () => {
        await create();
        await openInfoForm();
        TestBed.inject(ActiveEstablishmentService).set(null);
        TestBed.inject(ActiveEstablishmentService).set(ID);
        await settle();

        expect(el.querySelector('form.establishment__info-form')).toBeNull();
        expect(el.querySelector('.establishment__open-info')).not.toBeNull();
      });

      it('Given_AnOpenSiteForm_When_Cancelled_Then_TheFocusGoesBackToTheAddSiteButton', async () => {
        await create();
        await click('.establishment__open-site');

        await click('.establishment__cancel-site');

        expect(document.activeElement).toBe(el.querySelector('.establishment__open-site'));
      });
    });

    describe('authorisation', () => {
      it('Given_AnEstablishment_When_Opened_Then_NoFileInputIsVisibleAndAButtonOffersTheUpload', async () => {
        await create();

        const input = el.querySelector('input[type=file].establishment__authorisation') as HTMLInputElement;
        expect(input.hidden).toBe(true);
        const button = el.querySelector('.establishment__upload-authorisation') as HTMLButtonElement;
        expect(button.textContent).toContain('Upload the authorisation');
        expect(button.getAttribute('aria-label')).toContain('(required)');
      });

      it('Given_TheUploadButton_When_Clicked_Then_TheHiddenFilePickerIsTriggered', async () => {
        await create();
        const input = el.querySelector('input[type=file].establishment__authorisation') as HTMLInputElement;
        const spy = vi.spyOn(input, 'click').mockImplementation(() => undefined);

        await click('.establishment__upload-authorisation');

        expect(spy).toHaveBeenCalledTimes(1);
      });

      it('Given_NoDocument_When_Opened_Then_ALabelSaysNoneIsUploaded', async () => {
        await create();

        expect(el.querySelector('.establishment__documents')?.textContent).toContain('No document uploaded yet');
      });
    });
  });

  describe('navigation to administration screens', () => {
    it('Given_AnEstablishmentAdmin_When_Opened_Then_MembersActsAndSettingsLinksAreShown', async () => {
      await create({ roles: ['establishment_admin'] });

      expect(el.querySelectorAll('.establishment__admin-links a')).toHaveLength(3);
    });

    it('Given_KeycloakDisabled_When_Opened_Then_AdminLinksAreShown', async () => {
      await create({ roles: ['secretary'] });
      keycloakEnabled = false;
      TestBed.inject(ActiveEstablishmentService).set(null);
      TestBed.inject(ActiveEstablishmentService).set(ID);
      await settle();

      expect(el.querySelector('.establishment__admin-links')).not.toBeNull();
    });

    it('Given_APractitionerWhoIsNotAdmin_When_Opened_Then_OnlyTheActsLinkIsShown', async () => {
      await create({ roles: ['practitioner'] });

      const links = Array.from(el.querySelectorAll('.establishment__admin-links a')).map((a) => a.getAttribute('href'));
      expect(links).toEqual(['/establishment/acts']);
    });

    it('Given_ASecretary_When_Opened_Then_AdminLinksAreHidden', async () => {
      await create({ roles: ['secretary'] });

      expect(el.querySelector('.establishment__admin-links')).toBeNull();
    });
  });

  // Présentation des écrans (RCT-12-16) : badge de statut, sévérité attendue par statut.
  it.each([
    ['draft', 'neutral'],
    ['pending_verification', 'info'],
    ['verified', 'success'],
    ['published', 'success'],
    ['rejected', 'danger'],
    ['suspended', 'danger'],
  ] as const)('Given_AnEstablishmentWithStatus%s_When_Opened_Then_TheStatusBadgeSeverityIs%s', async (status, severity) => {
    await create({ current: establishment({ status }) });

    expect(el.querySelector('.establishment__status .hy-status-badge')?.getAttribute('data-severity')).toBe(severity);
  });
});
