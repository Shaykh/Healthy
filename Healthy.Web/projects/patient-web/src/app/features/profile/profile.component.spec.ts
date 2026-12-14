import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { listReferentials, PatientProfile, updateMyPatientProfile } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { PatientSession } from '../../core/patient-session';
import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../testing/notifications';
import { problem } from '../../testing/problem';
import { ScreenHarness } from '../../testing/screen-harness';
import { EN, ERR, T } from '../../testing/translations';
import { ProfileComponent } from './profile.component';

const COMMUNES = [
  { code: 'ABJ-COCODY', label: 'Cocody' },
  { code: 'ABJ-YOP', label: 'Yopougon' },
];

const profile = (overrides: Partial<PatientProfile> = {}): PatientProfile => ({
  id: 'p-1',
  firstName: 'Awa',
  lastName: 'Koné',
  dateOfBirth: '1990-04-02',
  phone: '+2250700000001',
  missingFields: ['gender'],
  coverages: [{ kind: 'cmu', number: '123', verified: false }],
  ...overrides,
});

describe('ProfileComponent (US-003, RG-005, D11)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<ProfileComponent>;
  let screen: ScreenHarness;
  let notifications: FakeNotifications;

  const create = async (current: PatientProfile, referentials: () => unknown = () => COMMUNES): Promise<void> => {
    api = new FakeApi()
      .on(listReferentials, referentials)
      .on(updateMyPatientProfile, (p: { body: object }) => ({ ...current, ...p.body, missingFields: [] }));
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ en: EN }), provideFakeApi(api), provideFakeNotifications(notifications)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(PatientSession).setProfile(current);
    fixture = TestBed.createComponent(ProfileComponent);
    screen = new ScreenHarness(fixture);
    await screen.settle();
  };

  const openForm = async (): Promise<void> => screen.click('.profile__open-form');

  it('Given_AProfileWithoutSex_When_Rendered_Then_TheIncompleteBannerListsTheMissingField', async () => {
    await create(profile());

    expect(screen.text('.profile__incomplete')).toContain(T.profile.incomplete.title);
    expect(Array.from(screen.el.querySelectorAll('.profile__incomplete li')).map((li) => li.textContent)).toEqual([T.profile.fields.gender]);
    expect(api.paramsOf(listReferentials)).toEqual([{ kind: 'communes' }]);
  });

  it('Given_ACompleteProfileOrNoIndicator_When_Rendered_Then_NoBanner', async () => {
    await create(profile({ missingFields: [] }));
    expect(screen.el.querySelector('.profile__incomplete')).toBeNull();
  });

  it('Given_AProfileWithoutMissingFieldsIndicator_When_Rendered_Then_NoBanner', async () => {
    await create(profile({ missingFields: undefined }));
    expect(screen.el.querySelector('.profile__incomplete')).toBeNull();
  });

  it('Given_AProfileWithCommuneAndEmergencyContact_When_Rendered_Then_TheSummaryShowsTheCommuneLabelAndTheContact', async () => {
    await create(
      profile({ communeCode: 'ABJ-YOP', gender: 'female', address: 'Rue 1', email: 'awa@example.org', emergencyContact: { name: 'Moussa', phone: '+2250700000009' } }),
    );

    const summary = screen.text('.profile__summary');
    expect(summary).toContain('Yopougon');
    expect(summary).toContain(T.profile.gender.female);
    expect(summary).toContain('Moussa +2250700000009');
    expect(summary).toContain('+2250700000001');
    expect(summary).toContain('Awa Koné');
  });

  it('Given_AnUnknownCommuneCodeAndNoOtherInformation_When_Rendered_Then_TheCodeIsShownAndMissingValuesSayNotProvided', async () => {
    await create(profile({ communeCode: 'XYZ' }));

    expect(screen.text('.profile__summary')).toContain('XYZ');
    expect(screen.text('.profile__summary')).toContain(T.profile.notProvided);
  });

  it('Given_NoCommune_When_Rendered_Then_TheCommuneIsNotProvided', async () => {
    await create(profile());

    expect(screen.text('.profile__summary')).toContain(T.profile.notProvided);
  });

  it('Given_TheCommunesCannotBeRead_When_Rendered_Then_TheTranslatedErrorIsShown', async () => {
    await create(profile(), () => {
      throw problem(503, 'gateway.upstream_unavailable');
    });

    expect(screen.text('.profile__error')).toContain(ERR.gateway.upstream_unavailable);
  });

  it('Given_TheScreen_When_Rendered_Then_TheFormIsHiddenUntilRequested', async () => {
    await create(profile());

    expect(screen.el.querySelector('form')).toBeNull();

    await openForm();

    expect(screen.el.querySelector('.profile__form')).not.toBeNull();
    expect((screen.el.querySelector('[formControlName="firstName"]') as HTMLInputElement).value).toBe('Awa');
    expect(document.activeElement).toBe(screen.el.querySelector('.profile__form input'));
    expect(screen.el.querySelectorAll('[formControlName="communeCode"] option').length).toBe(3);
  });

  it('Given_ThePrefilledForm_When_Cancelling_Then_TheSummaryIsBackAndNothingIsSent', async () => {
    await create(profile({ emergencyContact: { name: 'Moussa', phone: '+2250700000009' } }));
    await openForm();

    await screen.click('.profile__cancel');

    expect(screen.el.querySelector('form')).toBeNull();
    expect(api.paramsOf(updateMyPatientProfile)).toEqual([]);
  });

  it('Given_SexAddressCommuneAndContact_When_Saving_Then_TheWholeProfileIsSentTheBannerDisappearsAndSuccessIsNotified', async () => {
    await create(profile());
    await openForm();

    await screen.fill('[formControlName="gender"]', 'female', 'change');
    await screen.fill('[formControlName="address"]', ' Rue 1 ');
    await screen.fill('[formControlName="communeCode"]', 'ABJ-COCODY', 'change');
    await screen.fill('[formControlName="email"]', 'awa@example.org');
    await screen.fill('[formControlName="emergencyName"]', 'Moussa');
    await screen.fill('[formControlName="emergencyPhone"]', '+2250700000009');
    await screen.submit('form');

    expect(api.paramsOf(updateMyPatientProfile)).toEqual([
      {
        body: {
          firstName: 'Awa',
          lastName: 'Koné',
          dateOfBirth: '1990-04-02',
          gender: 'female',
          address: 'Rue 1',
          communeCode: 'ABJ-COCODY',
          email: 'awa@example.org',
          emergencyContact: { name: 'Moussa', phone: '+2250700000009' },
          coverages: [{ kind: 'cmu', number: '123', verified: false }],
        },
      },
    ]);
    expect(screen.el.querySelector('.profile__incomplete')).toBeNull();
    expect(screen.el.querySelector('form')).toBeNull();
    expect(notifications.summaries('success')).toEqual([T.profile.saved]);
  });

  it('Given_OptionalFieldsLeftBlank_When_Saving_Then_TheyAreNotSent', async () => {
    await create(profile());
    await openForm();

    await screen.submit('form');

    const body = (api.paramsOf(updateMyPatientProfile)[0] as { body: Record<string, unknown> }).body;
    expect(body['gender']).toBeUndefined();
    expect(body['address']).toBeUndefined();
    expect(body['communeCode']).toBeUndefined();
    expect(body['email']).toBeUndefined();
    expect(body['emergencyContact']).toBeUndefined();
  });

  it('Given_OnlyAContactName_When_Saving_Then_TheContactIsSentWithAnEmptyPhone', async () => {
    await create(profile());
    await openForm();

    await screen.fill('[formControlName="emergencyName"]', 'Moussa');
    await screen.submit('form');

    expect((api.paramsOf(updateMyPatientProfile)[0] as { body: { emergencyContact: unknown } }).body.emergencyContact).toEqual({ name: 'Moussa', phone: '' });
  });

  it('Given_RequiredFieldsCleared_When_Saving_Then_ErrorsAreShownAndNothingIsSent', async () => {
    await create(profile());
    await openForm();

    await screen.fill('[formControlName="lastName"]', '');
    await screen.fill('[formControlName="firstName"]', '');
    await screen.fill('[formControlName="dateOfBirth"]', '');
    await screen.submit('form');

    expect(Array.from(screen.el.querySelectorAll('mat-error')).map((e) => e.textContent?.trim())).toEqual([T.form.required, T.form.required, T.form.required]);
    expect(api.paramsOf(updateMyPatientProfile)).toEqual([]);
  });

  it('Given_ADateOfBirthUnder18_When_Saving_Then_TheUnderageMessageIsShownAndNothingIsSent', async () => {
    await create(profile());
    await openForm();

    await screen.fill('[formControlName="dateOfBirth"]', `${new Date().getFullYear() - 5}-01-01`);
    await screen.submit('form');

    expect(screen.text('mat-error')).toContain(ERR.patient.underage);
    expect(api.paramsOf(updateMyPatientProfile)).toEqual([]);
  });

  it('Given_AnInvalidEmail_When_Saving_Then_TheEmailErrorIsShown', async () => {
    await create(profile());
    await openForm();

    await screen.fill('[formControlName="email"]', 'not-an-email');
    await screen.submit('form');

    expect(screen.text('mat-error')).toContain(T.form.invalidEmail);
    expect(api.paramsOf(updateMyPatientProfile)).toEqual([]);
  });

  it('Given_TheServerRefuses_When_Saving_Then_TheTranslatedMessageIsShownAtTheTopAndNotifiedAndTheFormStaysOpen', async () => {
    await create(profile());
    api.on(updateMyPatientProfile, () => {
      throw problem(400, 'patient.underage');
    });
    await openForm();

    await screen.submit('form');

    expect(screen.text('.profile__error')).toContain(ERR.patient.underage);
    expect(notifications.summaries('error')).toEqual([ERR.patient.underage]);
    expect(screen.el.querySelector('form')).not.toBeNull();
  });
});
