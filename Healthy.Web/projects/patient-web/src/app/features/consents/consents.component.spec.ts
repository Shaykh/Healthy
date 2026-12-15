import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { Consent, getConsentRequirements, getMyPatientProfile, grantConsent, listMyConsents, listMyDependents, PatientProfile, revokeConsent } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { ConfirmOptions, ConfirmService } from '@healthy/shared/ui';

import { PatientSession } from '../../core/patient-session';
import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../testing/notifications';
import { problem } from '../../testing/problem';
import { ScreenHarness } from '../../testing/screen-harness';
import { EN, ERR, T } from '../../testing/translations';
import { ConsentsComponent } from './consents.component';

const REQUIREMENTS = {
  items: [
    { kind: 'terms_of_use', version: '2026-12', text: 'Terms text', required: true },
    { kind: 'data_processing', version: '2026-12', text: 'Data text', required: true },
  ],
};
const LEGAL: PatientProfile = { id: 'd-1', firstName: 'Kofi', lastName: 'Koné', legalRepresentative: true };
const CARER: PatientProfile = { id: 'd-2', firstName: 'Mariam', lastName: 'Koné', legalRepresentative: false };

const consent = (id: string, kind: string, overrides: Partial<Consent> = {}): Consent => ({
  id,
  kind,
  version: '2026-12',
  patientId: 'p-1',
  grantedAt: '2026-12-10T09:00:00Z',
  ...overrides,
});

describe('ConsentsComponent (US-005, US-004 c3, RG-009, D11)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<ConsentsComponent>;
  let screen: ScreenHarness;
  let notifications: FakeNotifications;
  let confirmed: ConfirmOptions[];
  let accept: boolean;
  /** Consentements de chaque personne, par identifiant de patient. */
  let store: Record<string, Consent[] | undefined>;

  const create = async (items: Record<string, Consent[] | undefined>, dependents: PatientProfile[] = [], initialError?: () => never): Promise<void> => {
    store = items;
    api = new FakeApi()
      .on(getConsentRequirements, () => REQUIREMENTS)
      .on(listMyDependents, () => dependents)
      .on(getMyPatientProfile, () => ({ id: 'p-1' }))
      .on(listMyConsents, (p: { patientId?: string }) => {
        initialError?.();
        const id = p.patientId ?? 'p-1';
        return { patientId: id, consentsComplete: true, items: store[id]?.map((c) => ({ ...c })) };
      })
      .on(revokeConsent, (p: { consentId: string }) => {
        for (const list of Object.values(store)) {
          list?.forEach((c) => (c.id === p.consentId ? (c.revokedAt = '2026-12-14T10:00:00Z') : undefined));
        }
        return {};
      })
      .on(grantConsent, (p: { body: { kind: string; version: string; patientId?: string } }) => {
        const id = p.body.patientId ?? 'p-1';
        store[id] = [...(store[id] ?? []), consent(`new-${p.body.kind}`, p.body.kind, { patientId: id, grantedAt: '2026-12-14T11:00:00Z' })];
        return {};
      });
    notifications = new FakeNotifications();
    confirmed = [];
    accept = true;
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        { provide: ConfirmService, useValue: { confirm: (o: ConfirmOptions) => (confirmed.push(o), accept && o.accept()) } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(PatientSession).setProfile({ id: 'p-1' });
    fixture = TestBed.createComponent(ConsentsComponent);
    screen = new ScreenHarness(fixture);
    await screen.settle();
  };

  const row = (kind: string): HTMLElement => screen.el.querySelector(`.consents__item[data-kind="${kind}"]`) as HTMLElement;

  it('Given_NoConsentAndNoDependent_When_Rendered_Then_BothKindsAreNotGrantedWithAGrantButtonAndNoPersonSelector', async () => {
    await create({ 'p-1': [] });

    expect(row('terms_of_use').querySelector('.consents__status')?.textContent).toContain(T.consents.status.none);
    expect(row('terms_of_use').querySelector('.consents__grant')?.textContent).toContain(T.consents.grant);
    expect(screen.el.querySelector('.consents__person')).toBeNull();
    expect(screen.text('.consents__empty')).toContain(T.consents.empty);
    expect(screen.el.querySelector('.consents__readonly')).toBeNull();
  });

  it('Given_GrantedConsents_When_Rendered_Then_TheDateAndTheVersionAreShownWithARevokeButtonAndTheHistory', async () => {
    await create({ 'p-1': [consent('c-1', 'terms_of_use'), consent('c-2', 'data_processing')] });

    expect(row('data_processing').querySelector('.consents__status')?.textContent).toContain(T.consents.status.granted);
    expect(row('data_processing').querySelector('.consents__meta')?.textContent).toContain('2026-12-10');
    expect(row('data_processing').querySelector('.consents__meta')?.textContent).toContain('2026-12');
    expect(row('data_processing').querySelector('.consents__revoke')).not.toBeNull();
    expect(screen.el.querySelectorAll('.consents__history tbody tr').length).toBe(2);
  });

  it('Given_TheDataProcessingConsent_When_RevokingThenRestoring_Then_TheStatusFollowsAndTheHistoryIsKept', async () => {
    await create({ 'p-1': [consent('c-1', 'terms_of_use'), consent('c-2', 'data_processing')] });

    await screen.click('[data-kind="data_processing"] .consents__revoke');

    expect(confirmed[0].message).toContain(T.consents.kinds.data_processing);
    expect(confirmed[0].danger).toBe(true);
    expect(api.paramsOf(revokeConsent)).toEqual([{ consentId: 'c-2' }]);
    expect(row('data_processing').querySelector('.consents__status')?.textContent).toContain(T.consents.status.revoked);
    expect(row('data_processing').querySelector('.consents__meta')?.textContent).toContain('2026-12-14');
    expect(notifications.summaries('success')).toEqual([T.consents.revoked]);

    await screen.click('[data-kind="data_processing"] .consents__grant');
    expect(api.paramsOf(grantConsent)).toEqual([]);
    await screen.click('[data-kind="data_processing"] .consents__accept');

    const call = api.paramsOf(grantConsent)[0] as { 'Idempotency-Key': string; body: unknown };
    expect(call.body).toEqual({ kind: 'data_processing', version: '2026-12', patientId: undefined });
    expect(call['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    expect(row('data_processing').querySelector('.consents__status')?.textContent).toContain(T.consents.status.granted);
    expect(notifications.summaries('success')).toEqual([T.consents.revoked, T.consents.restored]);
    expect(screen.el.querySelectorAll('.consents__history tbody tr').length).toBe(3);
    expect(screen.text('.consents__history')).toContain('2026-12-14');
  });

  const panel = (kind: string): HTMLElement | null => row(kind).querySelector('.consents__text-panel');

  it('Given_ARevokedConsent_When_Restoring_Then_TheCurrentTextIsShownAndNothingIsSentBeforeAcceptance', async () => {
    await create({ 'p-1': [consent('c-1', 'terms_of_use', { revokedAt: '2026-12-12T10:00:00Z' })] });

    await screen.click('[data-kind="terms_of_use"] .consents__grant');

    expect(panel('terms_of_use')?.textContent).toContain('Terms text');
    expect(panel('terms_of_use')?.textContent).toContain('2026-12');
    expect(row('terms_of_use').querySelector('.consents__accept')?.textContent).toContain(T.onboarding.consents.accept);
    expect(api.paramsOf(grantConsent)).toEqual([]);
  });

  it('Given_TheTextShown_When_Accepting_Then_TheConsentIsGrantedForTheDisplayedVersion', async () => {
    await create({ 'p-1': [] });

    await screen.click('[data-kind="data_processing"] .consents__grant');
    await screen.click('[data-kind="data_processing"] .consents__accept');

    expect((api.paramsOf(grantConsent)[0] as { body: unknown }).body).toEqual({ kind: 'data_processing', version: '2026-12', patientId: undefined });
    expect(panel('data_processing')).toBeNull();
  });

  it('Given_TheTextShown_When_Cancelling_Then_NoCall', async () => {
    await create({ 'p-1': [] });

    await screen.click('[data-kind="data_processing"] .consents__grant');
    await screen.click('[data-kind="data_processing"] .consents__cancel');

    expect(api.paramsOf(grantConsent)).toEqual([]);
    expect(panel('data_processing')).toBeNull();
  });

  it('Given_AGrantedConsent_When_ReadingTheText_Then_TheTextAndVersionAreShown', async () => {
    await create({ 'p-1': [consent('c-1', 'terms_of_use')] });
    expect((row('terms_of_use').querySelector('.consents__read') as HTMLElement).getAttribute('aria-expanded')).toBe('false');

    await screen.click('[data-kind="terms_of_use"] .consents__read');

    expect(panel('terms_of_use')?.textContent).toContain('Terms text');
    expect(panel('terms_of_use')?.textContent).toContain('2026-12');
    expect(row('terms_of_use').querySelector('.consents__accept')).toBeNull();
    expect((row('terms_of_use').querySelector('.consents__read') as HTMLElement).getAttribute('aria-expanded')).toBe('true');

    await screen.click('[data-kind="terms_of_use"] .consents__read');

    expect(panel('terms_of_use')).toBeNull();
  });

  it('Given_ACarer_When_ReadingTheText_Then_TextShownAndNoWriteAction', async () => {
    await create({ 'p-1': [], 'd-2': [] }, [CARER]);
    await screen.fill('.consents__select', 'd-2', 'change');

    await screen.click('[data-kind="terms_of_use"] .consents__read');

    expect(panel('terms_of_use')?.textContent).toContain('Terms text');
    expect(row('terms_of_use').querySelector('.consents__accept')).toBeNull();
    expect(row('terms_of_use').querySelector('.consents__grant')).toBeNull();
  });

  it('Given_ARequirementWithoutText_When_Rendered_Then_NoReadingNorGrantingIsPossible', async () => {
    await create({ 'p-1': [] });
    api.on(getConsentRequirements, () => ({ items: [{ kind: 'terms_of_use', version: '2026-12', required: true }] }));
    fixture = TestBed.createComponent(ConsentsComponent);
    screen = new ScreenHarness(fixture);
    await screen.settle();

    expect((row('terms_of_use').querySelector('.consents__grant') as HTMLButtonElement).disabled).toBe(true);
    expect((row('terms_of_use').querySelector('.consents__read') as HTMLButtonElement).disabled).toBe(true);
    expect(api.paramsOf(grantConsent)).toEqual([]);
  });

  it('Given_AKindNeverGranted_When_Granting_Then_TheGrantedMessageIsNotified', async () => {
    await create({ 'p-1': [] });

    await screen.click('[data-kind="terms_of_use"] .consents__grant');
    await screen.click('[data-kind="terms_of_use"] .consents__accept');

    expect(notifications.summaries('success')).toEqual([T.consents.granted]);
  });

  it('Given_TheConfirmationIsDeclined_When_Revoking_Then_NothingIsSent', async () => {
    await create({ 'p-1': [consent('c-1', 'terms_of_use')] });
    accept = false;

    await screen.click('[data-kind="terms_of_use"] .consents__revoke');

    expect(api.paramsOf(revokeConsent)).toEqual([]);
  });

  it('Given_TheOwnConsents_When_Loaded_Then_TheRegistrationStateIsRefreshed', async () => {
    await create({ 'p-1': [] });

    expect(api.paramsOf(getMyPatientProfile).length).toBeGreaterThan(0);
  });

  it('Given_ADependentWhoseLegalRepresentativeIAm_When_Selecting_Then_HisConsentsAreReadAndCanBeGranted', async () => {
    await create({ 'p-1': [], 'd-1': [consent('c-9', 'terms_of_use', { patientId: 'd-1' })] }, [LEGAL]);
    expect(Array.from(screen.el.querySelectorAll('.consents__select option')).map((o) => o.textContent)).toEqual([T.consents.myself, 'Kofi Koné']);

    await screen.fill('.consents__select', 'd-1', 'change');

    expect(api.paramsOf(listMyConsents).at(-1)).toEqual({ patientId: 'd-1' });
    expect(screen.el.querySelector('.consents__readonly')).toBeNull();
    expect(row('terms_of_use').querySelector('.consents__revoke')).not.toBeNull();

    await screen.click('[data-kind="data_processing"] .consents__grant');
    await screen.click('[data-kind="data_processing"] .consents__accept');

    expect((api.paramsOf(grantConsent)[0] as { body: { patientId: string } }).body.patientId).toBe('d-1');
  });

  it('Given_ADependentOfWhomIAmOnlyTheCarer_When_Selecting_Then_TheScreenIsReadOnlyWithoutAnyButton', async () => {
    await create({ 'p-1': [], 'd-2': [consent('c-8', 'terms_of_use', { patientId: 'd-2' })] }, [CARER]);

    await screen.fill('.consents__select', 'd-2', 'change');

    expect(screen.text('.consents__readonly')).toContain(T.consents.readOnly);
    expect(row('terms_of_use').querySelector('.consents__status')?.textContent).toContain(T.consents.status.granted);
    expect(screen.el.querySelector('.consents__revoke')).toBeNull();
    expect(screen.el.querySelector('.consents__grant')).toBeNull();
  });

  it('Given_ACarerCallingDirectly_When_TheServerRefuses_Then_TheTranslatedCodeIsShownAndNoSuccessIsNotified', async () => {
    await create({ 'p-1': [consent('c-1', 'terms_of_use')] });
    api.on(revokeConsent, () => {
      throw problem(403, 'compliance.consent_requires_legal_representative');
    });

    await screen.click('[data-kind="terms_of_use"] .consents__revoke');

    expect(screen.text('.consents__error')).toContain(ERR.compliance.consent_requires_legal_representative);
    expect(notifications.summaries('success')).toEqual([]);
  });

  it('Given_ADependentWithoutNames_When_Rendered_Then_TheSelectorStillListsHim', async () => {
    await create({ 'p-1': [] }, [{ id: 'd-9' }]);

    expect(screen.el.querySelectorAll('.consents__select option').length).toBe(2);
  });

  it('Given_AResponseWithoutItems_When_Rendered_Then_TheHistoryIsEmpty', async () => {
    await create({ 'p-1': undefined });

    expect(screen.el.querySelector('.consents__empty')).not.toBeNull();
  });

  it('Given_TheConsentsCannotBeRead_When_Rendered_Then_TheTranslatedErrorIsShown', async () => {
    await create({}, [], () => {
      throw problem(503, 'gateway.upstream_unavailable');
    });

    expect(screen.text('.consents__error')).toContain(ERR.gateway.upstream_unavailable);
  });
});
