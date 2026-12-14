import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { updateMyPatientProfile } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { TokenRefreshService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { PatientSession } from '../../core/patient-session';
import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../testing/notifications';
import { problem } from '../../testing/problem';
import { ScreenHarness } from '../../testing/screen-harness';
import { EN, ERR, T } from '../../testing/translations';
import { OnboardingProfileComponent } from './onboarding-profile.component';

describe('OnboardingProfileComponent (US-001 c4, D6, D11)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<OnboardingProfileComponent>;
  let screen: ScreenHarness;
  let notifications: FakeNotifications;
  let refreshUntil: ReturnType<typeof vi.fn>;
  let navigate: ReturnType<typeof vi.spyOn>;

  const create = async (phone: string | null = '+2250700000001'): Promise<void> => {
    api = new FakeApi().on(updateMyPatientProfile, (p: { body: { firstName: string } }) => ({ id: 'p-1', firstName: p.body.firstName }));
    notifications = new FakeNotifications();
    refreshUntil = vi.fn(() => Promise.resolve(true));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        { provide: TokenRefreshService, useValue: { refreshUntil } },
        { provide: AuthService, useValue: { preferredUsername: () => phone } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(OnboardingProfileComponent);
    screen = new ScreenHarness(fixture);
    await screen.settle();
  };

  const fillIdentity = async (dateOfBirth: string): Promise<void> => {
    await screen.fill('[formControlName="lastName"]', '  Koné ');
    await screen.fill('[formControlName="firstName"]', 'Awa');
    await screen.fill('[formControlName="dateOfBirth"]', dateOfBirth);
  };

  it('Given_TheStep_When_Rendered_Then_ThePhoneOfTheAccountIsShownReadOnlyAndRequiredFieldsAreMarked', async () => {
    await create();

    const phone = screen.el.querySelector('.onboarding__phone') as HTMLInputElement;
    expect(phone.value).toBe('+2250700000001');
    expect(phone.readOnly).toBe(true);
    expect(screen.text('.onboarding__hint')).toContain('asterisk');
    expect(screen.el.querySelector('[formControlName="lastName"]')?.hasAttribute('required')).toBe(true);
  });

  it('Given_NoSignedInPhone_When_Rendered_Then_TheFieldIsEmpty', async () => {
    await create(null);

    expect((screen.el.querySelector('.onboarding__phone') as HTMLInputElement).value).toBe('');
  });

  it('Given_AnEmptyForm_When_Saving_Then_RequiredErrorsAreShownAndNothingIsSent', async () => {
    await create();

    await screen.submit('form');

    expect(screen.el.querySelectorAll('mat-error').length).toBe(3);
    expect(api.paramsOf(updateMyPatientProfile)).toEqual([]);
  });

  it('Given_ADateOfBirthUnder18_When_Saving_Then_TheInvitationToAddAsADependentIsShownOnScreenAndNothingIsSent', async () => {
    await create();
    const year = new Date().getFullYear() - 10;

    await fillIdentity(`${year}-05-12`);
    await screen.submit('form');

    expect(screen.text('.onboarding__error')).toContain(ERR.patient.underage);
    expect(notifications.summaries('error')).toEqual([ERR.patient.underage]);
    expect(api.paramsOf(updateMyPatientProfile)).toEqual([]);
  });

  it('Given_AValidIdentity_When_Saving_Then_TheProfileIsCreatedWithoutPhoneTheTokenIsRefreshedForPatientIdAndTheConsentsStepOpens', async () => {
    await create();

    await fillIdentity('1990-04-02');
    await screen.submit('form');

    expect(api.paramsOf(updateMyPatientProfile)).toEqual([
      { body: { firstName: 'Awa', lastName: 'Koné', dateOfBirth: '1990-04-02', gender: undefined } },
    ]);
    expect(TestBed.inject(PatientSession).profile()?.id).toBe('p-1');
    expect(notifications.summaries('success')).toEqual([T.onboarding.profile.saved]);
    const isReady = refreshUntil.mock.calls[0][0] as (auth: { patientId: () => string | null }) => boolean;
    expect(isReady({ patientId: () => 'p-1' })).toBe(true);
    expect(isReady({ patientId: () => null })).toBe(false);
    expect(navigate).toHaveBeenCalledWith('/onboarding/consents');
  });

  it('Given_AGender_When_Saving_Then_ItIsSent', async () => {
    await create();

    await fillIdentity('1990-04-02');
    await screen.fill('[formControlName="gender"]', 'female', 'change');
    await screen.submit('form');

    expect((api.paramsOf(updateMyPatientProfile)[0] as { body: { gender: string } }).body.gender).toBe('female');
  });

  it('Given_TheClaimDoesNotAppearIn30Seconds_When_Saving_Then_CreationInProgressIsShownAndContinueRetriesThenOpensTheNextStep', async () => {
    await create();
    refreshUntil.mockResolvedValueOnce(false);

    await fillIdentity('1990-04-02');
    await screen.submit('form');

    expect(screen.text('.onboarding__pending')).toContain(T.onboarding.profile.creationInProgress);
    expect(navigate).not.toHaveBeenCalled();

    await screen.click('.onboarding__resume');

    expect(screen.el.querySelector('.onboarding__pending')).toBeNull();
    expect(navigate).toHaveBeenCalledWith('/onboarding/consents');
  });

  it('Given_TheServerRefusesTheAge_When_Saving_Then_TheTranslatedMessageIsShown', async () => {
    await create();
    api.on(updateMyPatientProfile, () => {
      throw problem(400, 'patient.underage');
    });

    await fillIdentity('1990-04-02');
    await screen.submit('form');

    expect(screen.text('.onboarding__error')).toContain(ERR.patient.underage);
    expect(navigate).not.toHaveBeenCalled();
  });
});
