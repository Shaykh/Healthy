import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { getConsentRequirements, getMyPatientProfile, grantConsent, listMyConsents } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../testing/notifications';
import { problem } from '../../testing/problem';
import { ScreenHarness } from '../../testing/screen-harness';
import { EN, ERR, T } from '../../testing/translations';
import { OnboardingConsentsComponent } from './onboarding-consents.component';

const REQUIREMENTS = {
  items: [
    { kind: 'terms_of_use', version: '2026-12', text: 'Terms text', required: true },
    { kind: 'data_processing', version: '2026-12', text: 'Data text', required: true },
  ],
};

describe('OnboardingConsentsComponent (RG-009, D4)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<OnboardingConsentsComponent>;
  let screen: ScreenHarness;
  let notifications: FakeNotifications;
  let navigate: ReturnType<typeof vi.spyOn>;

  const create = async (requirements: () => unknown = () => REQUIREMENTS): Promise<void> => {
    api = new FakeApi()
      .on(getConsentRequirements, requirements)
      .on(grantConsent, () => ({ id: 'c-1' }))
      .on(getMyPatientProfile, () => ({ id: 'p-1' }))
      .on(listMyConsents, () => ({ patientId: 'p-1', consentsComplete: true, items: [] }));
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideTestTransloco({ en: EN }), provideFakeApi(api), provideFakeNotifications(notifications)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(OnboardingConsentsComponent);
    screen = new ScreenHarness(fixture);
    await screen.settle();
  };

  it('Given_TheCurrentTexts_When_Rendered_Then_EachTextAndItsVersionIsDisplayed', async () => {
    await create();

    const texts = Array.from(screen.el.querySelectorAll('.onboarding__consent-text')).map((p) => p.textContent);
    expect(texts).toEqual(['Terms text', 'Data text']);
    expect(screen.text('.onboarding__consent-version')).toContain('2026-12');
    expect(screen.el.querySelector('h2')?.textContent).toContain(T.consents.kinds.terms_of_use);
  });

  it('Given_NothingAccepted_When_Submitting_Then_RefusedWithAMessageAndNoCall', async () => {
    await create();

    await screen.click('.onboarding__submit');

    expect(screen.text('.onboarding__error')).toContain(T.onboarding.consents.mustAccept);
    expect(notifications.summaries('error')).toEqual([T.onboarding.consents.mustAccept]);
    expect(api.paramsOf(grantConsent)).toEqual([]);
  });

  it('Given_OnlyOneTextAccepted_When_Submitting_Then_StillRefused', async () => {
    await create();

    await screen.check('[data-kind="terms_of_use"]', true);
    await screen.click('.onboarding__submit');

    expect(api.paramsOf(grantConsent)).toEqual([]);
  });

  it('Given_BothTextsAccepted_When_Submitting_Then_BothConsentsAreGrantedForTheDisplayedVersionAndTheAccessIsOpened', async () => {
    await create();

    await screen.check('[data-kind="terms_of_use"]', true);
    await screen.check('[data-kind="data_processing"]', true);
    await screen.click('.onboarding__submit');

    const calls = api.paramsOf(grantConsent) as { 'Idempotency-Key': string; body: unknown }[];
    expect(calls.map((c) => c.body)).toEqual([
      { kind: 'terms_of_use', version: '2026-12' },
      { kind: 'data_processing', version: '2026-12' },
    ]);
    expect(calls[0]['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    expect(notifications.summaries('success')).toEqual([T.onboarding.consents.saved]);
    expect(navigate).toHaveBeenCalledWith('/');
  });

  it('Given_AKeptBookingChoice_When_RegistrationEnds_Then_ItIsReopenedOnce', async () => {
    sessionStorage.setItem('hy.patient.returnUrl', '/rendez-vous/reserver?slotId=s');
    await create();

    await screen.check('[data-kind="terms_of_use"]', true);
    await screen.check('[data-kind="data_processing"]', true);
    await screen.click('.onboarding__submit');

    expect(navigate).toHaveBeenCalledWith('/rendez-vous/reserver?slotId=s');
    expect(sessionStorage.getItem('hy.patient.returnUrl')).toBeNull();
  });

  it('Given_ATextUncheckedAgain_When_Submitting_Then_ItIsRefusedAgain', async () => {
    await create();

    await screen.check('[data-kind="terms_of_use"]', true);
    await screen.check('[data-kind="data_processing"]', true);
    await screen.check('[data-kind="data_processing"]', false);
    await screen.click('.onboarding__submit');

    expect(api.paramsOf(grantConsent)).toEqual([]);
  });

  it('Given_ANewerVersionInForce_When_Granting_Then_TheTranslatedRefusalIsShown', async () => {
    await create();
    api.on(grantConsent, () => {
      throw problem(400, 'compliance.unknown_consent_version');
    });

    await screen.check('[data-kind="terms_of_use"]', true);
    await screen.check('[data-kind="data_processing"]', true);
    await screen.click('.onboarding__submit');

    expect(screen.text('.onboarding__error')).toContain(ERR.compliance.unknown_consent_version);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('Given_TheTextsCannotBeRead_When_Rendered_Then_TheErrorIsShown', async () => {
    await create(() => {
      throw problem(503, 'gateway.upstream_unavailable');
    });

    expect(screen.text('.onboarding__error')).toContain(ERR.gateway.upstream_unavailable);
    expect(screen.el.querySelectorAll('.onboarding__consent').length).toBe(0);
  });
});
