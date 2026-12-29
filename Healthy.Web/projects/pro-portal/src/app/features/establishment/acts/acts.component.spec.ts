import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';
import { createAct, listActs, listMembers } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR } from '../../../testing/translations';
import { ActsComponent } from './acts.component';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';

let notifications: FakeNotifications;

const ID = '11111111-1111-4111-8111-111111111111';

describe('ActsComponent (US-011, RG-018)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<ActsComponent>;
  let ui: ScreenHarness;

  beforeEach(async () => {
    sessionStorage.clear();
    api = new FakeApi()
      .on(listActs, () => [{ id: 'a1', label: 'Consultation', professionalId: 'p1', durationMinutes: 30, feeXof: 10000, depositXof: 2000, cmuCovered: true }])
      .on(listMembers, () => [
        { id: 'm1', professionalId: 'p1', professionalEmail: 'awa@example.ci', roles: ['practitioner'], status: 'active' },
        { id: 'm2', professionalId: 'p2', professionalEmail: 'sec@example.ci', roles: ['secretary'], status: 'active' },
        { id: 'm3', professionalEmail: 'invite@example.ci', roles: ['practitioner'], status: 'invited' },
        { id: 'm4', professionalId: 'p4', professionalEmail: 'norole@example.ci', status: 'active' },
      ]);
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        // Sans Keycloak (développement) : mode administrateur, tous les praticiens proposés.
        { provide: AuthService, useValue: { isKeycloakEnabled: () => false, establishments: signal([]), professionalId: signal(null) } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(ActiveEstablishmentService).set(ID);
    fixture = TestBed.createComponent(ActsComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();
  });

  afterEach(() => sessionStorage.clear());

  /** Ouvre le formulaire d'ajout (bouton « Ajouter un acte », RCT-12-14). */
  const openForm = (): Promise<void> => ui.click('.acts__open-form');

  const fillAct = async (values: Record<string, string>): Promise<void> => {
    await openForm();
    for (const [name, value] of Object.entries(values)) {
      await ui.fill(`form.acts__form [formControlName="${name}"]`, value, name === 'professionalId' ? 'change' : 'input');
    }
  };

  it('Given_AnAct_When_Listed_Then_ItsFeeIsShownInFcfaWithAThousandsSeparator', () => {
    expect(ui.text('.acts__row')).toContain('10,000\u00a0FCFA');
  });

  it('Given_Acts_When_Opened_Then_TheyAreListedAndOnlyActivePractitionersAreOffered', async () => {
    expect(ui.el.querySelectorAll('.acts__row')).toHaveLength(1);
    expect(ui.text('.acts__row')).toContain('Consultation');
    await openForm();
    const options = Array.from(ui.el.querySelectorAll('select[formControlName="professionalId"] option')).map(
      (o) => (o as HTMLOptionElement).value,
    );
    expect(options).toEqual(['', 'p1']);
  });

  it('Given_ADurationNotMultipleOfFive_When_Created_Then_BlockedLocally', async () => {
    await fillAct({ label: 'Soin', professionalId: 'p1', durationMinutes: '12', feeXof: '5000' });
    await ui.submit('form.acts__form');

    expect(api.paramsOf(createAct)).toHaveLength(0);
    expect(ui.el.querySelector('.acts__duration-error')).not.toBeNull();
  });

  it('Given_ADurationOver240_When_Created_Then_BlockedLocally', async () => {
    await fillAct({ label: 'Soin', professionalId: 'p1', durationMinutes: '245', feeXof: '5000' });
    await ui.submit('form.acts__form');

    expect(api.paramsOf(createAct)).toHaveLength(0);
  });

  it('Given_AValidAct_When_Created_Then_SentWithEstablishmentAndIdempotencyKeyAndListReloaded', async () => {
    api.on(createAct, () => ({ id: 'a2' }));
    await fillAct({ label: 'Soin', professionalId: 'p1', durationMinutes: '45', feeXof: '5000', depositXof: '1000' });
    await ui.check('form.acts__form input[formControlName="cmuCovered"]', true);

    await ui.submit('form.acts__form');

    const params = api.paramsOf(createAct)[0] as { 'X-Establishment-Id': string; 'Idempotency-Key': string; body: unknown };
    expect(params['X-Establishment-Id']).toBe(ID);
    expect(params['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    expect(params.body).toEqual({
      label: 'Soin',
      professionalId: 'p1',
      durationMinutes: 45,
      feeXof: 5000,
      depositXof: 1000,
      cmuCovered: true,
      onlineBooking: false,
    });
    expect(api.paramsOf(listActs)).toHaveLength(2);
    expect(notifications.summaries('success')).toEqual(['Act created.']);
  });

  it('Given_AProfessionalWhoIsNotAPractitioner_When_Created_Then_TheCodeIsTranslated', async () => {
    api.on(createAct, () => {
      throw problem(404, 'staff.act_professional_not_practitioner');
    });
    await fillAct({ label: 'Soin', professionalId: 'p1', durationMinutes: '30', feeXof: '5000' });

    await ui.submit('form.acts__form');

    expect(ui.text('.acts__error')).toContain(ERR.staff.act_professional_not_practitioner);
    expect(notifications.summaries('error')[0]).toContain(ERR.staff.act_professional_not_practitioner);
  });

  it('Given_NoActiveEstablishment_When_Opened_Then_NothingIsLoaded', async () => {
    const calls = api.calls.length;
    TestBed.inject(ActiveEstablishmentService).set(null);
    await ui.settle();

    expect(api.calls.length).toBe(calls);
    expect(ui.el.querySelectorAll('.acts__row')).toHaveLength(0);
  });

  // Formulaire affiché à la demande (RCT-12-14).
  describe('on-demand form (RCT-12-14)', () => {
    const labelField = (): HTMLInputElement => ui.el.querySelector('form.acts__form [formControlName="label"]') as HTMLInputElement;

    it('Given_Acts_When_Opened_Then_NoFormIsShownAndAnAddButtonIsOffered', () => {
      expect(ui.el.querySelector('form.acts__form')).toBeNull();
      expect(ui.text('.acts__open-form')).toContain('Add an act');
      expect(ui.el.querySelectorAll('.acts__row')).toHaveLength(1);
    });

    it('Given_TheAddButton_When_Clicked_Then_TheFormIsShownTheButtonIsHiddenAndTheFirstFieldFocused', async () => {
      await openForm();

      expect(ui.el.querySelector('form.acts__form')).not.toBeNull();
      expect(ui.el.querySelector('.acts__open-form')).toBeNull();
      expect(document.activeElement).toBe(labelField());
    });

    it('Given_AnOpenForm_When_Cancelled_Then_TheInputIsDiscardedAndTheFocusGoesBackToTheButton', async () => {
      await fillAct({ label: 'Soin', professionalId: 'p1', durationMinutes: '12', feeXof: '5000' });
      await ui.submit('form.acts__form');
      expect(ui.el.querySelector('.acts__duration-error')).not.toBeNull();

      await ui.click('.acts__cancel');

      expect(ui.el.querySelector('form.acts__form')).toBeNull();
      expect(document.activeElement).toBe(ui.el.querySelector('.acts__open-form'));
      await openForm();
      expect(labelField().value).toBe('');
      expect((ui.el.querySelector('form.acts__form [formControlName="durationMinutes"]') as HTMLInputElement).value).toBe('30');
      expect(ui.el.querySelector('.acts__duration-error')).toBeNull();
    });

    it('Given_AValidAct_When_Created_Then_TheFormIsClosedAndTheNewListIsRead', async () => {
      api.on(createAct, () => ({ id: 'a2' }));
      api.on(listActs, () => [
        { id: 'a1', label: 'Consultation', durationMinutes: 30, feeXof: 10000 },
        { id: 'a2', label: 'Soin', durationMinutes: 45, feeXof: 5000 },
      ]);
      await fillAct({ label: 'Soin', professionalId: 'p1', durationMinutes: '45', feeXof: '5000' });

      await ui.submit('form.acts__form');

      expect(ui.el.querySelector('form.acts__form')).toBeNull();
      expect(ui.el.querySelectorAll('.acts__row')).toHaveLength(2);
      await openForm();
      expect(labelField().value).toBe('');
    });

    it('Given_AServerError_When_Created_Then_TheFormStaysOpenWithTheInput', async () => {
      api.on(createAct, () => {
        throw problem(404, 'staff.act_professional_not_practitioner');
      });
      await fillAct({ label: 'Soin', professionalId: 'p1', durationMinutes: '30', feeXof: '5000' });

      await ui.submit('form.acts__form');

      expect(ui.el.querySelector('form.acts__form')).not.toBeNull();
      expect(labelField().value).toBe('Soin');
    });

    it('Given_AnInvalidForm_When_Created_Then_TheFormStaysOpen', async () => {
      await openForm();

      await ui.submit('form.acts__form');

      expect(ui.el.querySelector('form.acts__form')).not.toBeNull();
      expect(api.paramsOf(createAct)).toHaveLength(0);
    });
  });
});

describe('ActsComponent en mode praticien (REV-12-002, US-011, POL-141 own-agenda)', () => {
  const memberships = signal<EstablishmentMembership[]>([]);
  const professionalId = signal<string | null>('p-me');
  let api: FakeApi;
  let fixture: ComponentFixture<ActsComponent>;
  let ui: ScreenHarness;

  const open = async (roles: string[]): Promise<void> => {
    sessionStorage.clear();
    memberships.set([{ id: ID, roles }]);
    api = new FakeApi()
      .on(listActs, () => [
        { id: 'a1', label: 'Mine', professionalId: 'p-me', durationMinutes: 30, feeXof: 1000, depositXof: 0 },
        { id: 'a2', label: 'Other', professionalId: 'p-other', durationMinutes: 30, feeXof: 2000, depositXof: 0 },
      ])
      .on(listMembers, () => {
        throw problem(403, 'authorization.forbidden');
      })
      .on(createAct, () => ({ id: 'a3' }));
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        { provide: AuthService, useValue: { isKeycloakEnabled: () => true, establishments: memberships, professionalId } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(ActiveEstablishmentService).set(ID);
    fixture = TestBed.createComponent(ActsComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();
  };

  afterEach(() => sessionStorage.clear());

  it('Given_APractitionerWhoIsNotAdmin_When_Opened_Then_ListMembersIsNotCalledAndActsAreListed', async () => {
    await open(['practitioner']);

    expect(api.paramsOf(listMembers)).toHaveLength(0);
    expect(api.paramsOf(listActs)).toHaveLength(1);
    expect(ui.el.querySelectorAll('.acts__row')).toHaveLength(2);
    expect(ui.el.querySelector('.acts__error')).toBeNull();
    await ui.click('.acts__open-form');
    expect(ui.el.querySelector('select[formControlName="professionalId"]')).toBeNull();
  });

  it('Given_APractitionerWhoIsNotAdmin_When_ActCreated_Then_ProfessionalIdIsTheOneOfTheToken', async () => {
    await open(['practitioner']);
    await ui.click('.acts__open-form');
    await ui.fill('form.acts__form [formControlName="label"]', 'Soin', 'input');
    await ui.fill('form.acts__form [formControlName="durationMinutes"]', '45', 'input');
    await ui.fill('form.acts__form [formControlName="feeXof"]', '5000', 'input');

    await ui.submit('form.acts__form');

    const params = api.paramsOf(createAct)[0] as { body: { professionalId: string } };
    expect(params.body.professionalId).toBe('p-me');
  });

  it('Given_APractitionerWithoutProfessionalIdInTheToken_When_ActCreated_Then_NothingIsSentAndAMessageIsShown', async () => {
    await open(['practitioner']);
    professionalId.set(null);
    await ui.click('.acts__open-form');
    await ui.fill('form.acts__form [formControlName="label"]', 'Soin', 'input');
    await ui.fill('form.acts__form [formControlName="feeXof"]', '5000', 'input');

    await ui.submit('form.acts__form');

    expect(api.paramsOf(createAct)).toHaveLength(0);
    // REV-12-006 : le champ « praticien » est masqué, le message doit apparaître dans la zone d'erreur.
    expect(ui.text('.acts__error')).toContain('Your professional profile is not linked to this session yet');
    professionalId.set('p-me');
  });

  it('Given_APractitionerWhoIsNotAdmin_When_Opened_Then_NoModificationControlIsOfferedOnOtherPractitionersActs', async () => {
    await open(['practitioner']);

    const rows = Array.from(ui.el.querySelectorAll('.acts__row'));
    const other = rows.find((row) => row.textContent?.includes('Other'));
    expect(other?.querySelector('button, a')).toBeNull();
  });

  it('Given_AnAdmin_When_Opened_Then_MembersAreLoadedAsBefore', async () => {
    await open(['establishment_admin']);
    api.on(listMembers, () => []);
    TestBed.inject(ActiveEstablishmentService).set(null);
    TestBed.inject(ActiveEstablishmentService).set(ID);
    await ui.settle();

    expect(api.paramsOf(listMembers).length).toBeGreaterThan(0);
  });
});
