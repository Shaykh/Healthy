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
  submitEstablishmentForVerification,
  updateEstablishment,
  uploadVerificationDocument,
} from '@healthy/shared/api';
import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';
import { ActiveEstablishmentService, EstablishmentNamesService, TokenRefreshService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';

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

  const settle = async (): Promise<void> => {
    for (let i = 0; i < 3; i++) {
      await fixture.whenStable();
      fixture.detectChanges();
      await new Promise((resolve) => setTimeout(resolve, 0));
    }
  };

  const create = async (options: { active?: boolean; roles?: string[]; current?: Establishment } = {}): Promise<void> => {
    sessionStorage.clear();
    keycloakEnabled = true;
    const { active = true, roles = ['establishment_admin'], current = establishment() } = options;
    memberships.set(active ? [{ id: ID, roles }] : []);
    summaries.set(active ? [{ id: ID }] : []);
    api = new FakeApi()
      .on(getEstablishment, () => current)
      .on(listSites, () => [])
      .on(listVerificationDocuments, () => [])
      .on(listReferentials, (p: { kind: string }) =>
        p.kind === 'communes' ? [{ code: 'cocody', label: 'Cocody', active: true }] : [],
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
        { provide: TokenRefreshService, useValue: { refreshUntil } },
        { provide: EstablishmentNamesService, useValue: { load, summaries, nameOf: (id: string) => id } },
        { provide: AuthService, useValue: { isKeycloakEnabled: () => keycloakEnabled, establishments: memberships } },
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

      expect(el.querySelector('form.establishment__create')).not.toBeNull();
      await submitForm('form.establishment__create');
      expect(api.paramsOf(createEstablishment)).toHaveLength(0);
      expect(el.querySelectorAll('mat-error').length).toBe(2);
    });

    it('Given_AValidForm_When_Created_Then_TheClaimIsAwaitedThenTheEstablishmentBecomesActive', async () => {
      await create({ active: false });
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
      refreshUntil.mockResolvedValue(false);
      api.on(createEstablishment, () => establishment());
      await fill('form.establishment__create [formControlName="name"]', 'Clinique');
      await fill('form.establishment__create select[formControlName="kind"]', 'clinic', 'change');

      await submitForm('form.establishment__create');

      expect(el.querySelector('.establishment__pending')?.textContent).toContain('in progress');
      expect(TestBed.inject(ActiveEstablishmentService).establishmentId()).toBeNull();
    });

    it('Given_ARefusedCreation_When_ProblemReturned_Then_TheTranslatedMessageIsShown', async () => {
      await create({ active: false });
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
      api.on(updateEstablishment, () => establishment({ name: 'Nouveau nom' }));
      await fill('form.establishment__info-form [formControlName="name"]', 'Nouveau nom');

      await submitForm('form.establishment__info-form');

      expect(api.paramsOf(updateEstablishment)[0]).toMatchObject({ establishmentId: ID, body: { name: 'Nouveau nom', kind: 'clinic' } });
      expect(notifications.summaries('success')).toEqual(['Establishment information saved.']);
    });

    it('Given_AnEmptyName_When_InfoSaved_Then_BlockedLocally', async () => {
      await create();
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
    const fillSite = async (values: Record<string, string>): Promise<void> => {
      for (const [name, value] of Object.entries(values)) {
        await fill(`form.establishment__site [formControlName="${name}"]`, value, name === 'communeCode' ? 'change' : 'input');
      }
    };

    it('Given_OnlyANameAndACommune_When_SiteAdded_Then_AcceptedWithoutPosition', async () => {
      await create();
      api.on(addSite, () => ({ id: 's1', name: 'Siège', commune: 'Cocody' }));

      await fillSite({ name: 'Siège', communeCode: 'cocody' });
      await submitForm('form.establishment__site');

      const params = api.paramsOf(addSite)[0] as { establishmentId: string; 'Idempotency-Key': string; body: Record<string, unknown> };
      expect(params.establishmentId).toBe(ID);
      expect(params['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
      expect(params.body).toMatchObject({ name: 'Siège', communeCode: 'cocody' });
      expect(params.body['location']).toBeUndefined();
      expect(notifications.summaries('success')).toEqual(['Site added.']);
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

      await fillSite({ name: 'Siège', communeCode: 'cocody', openingHours: 'Lun-Ven 8h-17h' });
      await submitForm('form.establishment__site');

      expect(api.paramsOf(addSite)[0]).toMatchObject({ body: { openingHours: { text: 'Lun-Ven 8h-17h' } } });
    });

    it('Given_OnlyALatitude_When_SiteAdded_Then_BlockedUntilTheLongitudeIsGiven', async () => {
      await create();
      api.on(addSite, () => ({ id: 's1' }));

      await fillSite({ name: 'Siège', communeCode: 'cocody', latitude: '5.35' });
      await submitForm('form.establishment__site');
      expect(api.paramsOf(addSite)).toHaveLength(0);
      expect(el.querySelector('.establishment__position-error')).not.toBeNull();

      await fillSite({ longitude: '-4.0' });
      await submitForm('form.establishment__site');
      expect(api.paramsOf(addSite)[0]).toMatchObject({ body: { location: { latitude: 5.35, longitude: -4 } } });
    });

    it('Given_AnOutOfRangeLatitude_When_SiteAdded_Then_Blocked', async () => {
      await create();

      await fillSite({ name: 'Siège', communeCode: 'cocody', latitude: '95', longitude: '-4' });
      await submitForm('form.establishment__site');

      expect(api.paramsOf(addSite)).toHaveLength(0);
    });

    it('Given_TheBrowserPosition_When_UseMyPosition_Then_LatitudeAndLongitudeAreFilled', async () => {
      await create();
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

      await fillSite({ name: 'Siège', communeCode: 'cocody' });
      await submitForm('form.establishment__site');

      expect(el.querySelector('.establishment__error')?.textContent).toContain(ERR.directory.invalid_site);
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

    it('Given_APractice_When_APdfIsPicked_Then_UploadedAsPracticeAuthorisation', async () => {
      await create({ current: establishment({ kind: 'practice' }) });
      api.on(uploadVerificationDocument, () => ({ id: 'd1', kind: 'practice_authorisation' }));

      await upload(new File(['%PDF'], 'autorisation.pdf', { type: 'application/pdf' }));

      expect(api.paramsOf(uploadVerificationDocument)[0]).toMatchObject({ body: { kind: 'practice_authorisation' } });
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
});
