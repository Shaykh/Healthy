import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { joinWaitlist, listMyDependents } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { abidjanDayKey, addDays, dayStartIso } from '@healthy/shared/ui';

import { openScreen, patientApi, Screen } from '../../../testing/appointments';
import { FakeApi } from '../../../testing/fake-api';
import { problem } from '../../../testing/problem';
import { ERR, T } from '../../../testing/translations';
import { WaitlistJoinComponent } from './waitlist-join.component';

@Component({ imports: [WaitlistJoinComponent], template: `<hy-waitlist-join professionalId="p-1" />` })
class HostComponent {}

const ROUTES = [{ path: 'directory/professionals/p-1', component: HostComponent }];
const TODAY = abidjanDayKey(new Date().toISOString());

describe('WaitlistJoinComponent (US-037)', () => {
  let api: FakeApi;

  const open = async (fake: FakeApi = patientApi().on(joinWaitlist, () => ({ id: 'w-1' }))): Promise<Screen> => {
    api = fake;
    return openScreen(api, ROUTES, '/directory/professionals/p-1');
  };
  const calls = () => api.paramsOf(joinWaitlist) as { 'Idempotency-Key': string; body: Record<string, string> }[];

  afterEach(() => sessionStorage.clear());

  it('Given_NoFreeSlot_When_JoiningForMyself_Then_OnlyThePractitionerIsSent', async () => {
    const { ui } = await open();

    await ui.click('.join__open');
    await ui.submit('.join__form');

    expect(calls()[0].body).toEqual({ professionalId: 'p-1' });
    expect(calls()[0]['Idempotency-Key']).toBeTruthy();
    expect(ui.text('.join__done')).toContain(T.appointments.waitlist.joined);
    expect(ui.el.querySelector('.join__done a')?.getAttribute('href')).toBe('/rendez-vous');
  });

  it('Given_ADependentAndAWindow_When_Submitted_Then_TheyAreSentAsInstants', async () => {
    const { ui } = await open();
    const from = addDays(TODAY, 1);
    const to = addDays(TODAY, 10);

    await ui.click('.join__open');
    await ui.fill('.join__patient', 'child', 'change');
    await ui.fill('.join__from', from);
    await ui.fill('.join__to', to);
    await ui.submit('.join__form');

    expect(calls()[0].body).toEqual({ professionalId: 'p-1', patientId: 'child', wantedFrom: dayStartIso(from), wantedTo: dayStartIso(addDays(to, 1)) });
  });

  it.each([
    ['end before start', addDays(TODAY, 5), addDays(TODAY, 2)],
    ['end in the past', '', addDays(TODAY, -1)],
  ])('Given_AnInvalidWindow_When_Submitted_Then_NothingIsSent (%s)', async (_label, from, to) => {
    const { ui } = await open();

    await ui.click('.join__open');
    await ui.fill('.join__from', from);
    await ui.fill('.join__to', to);
    await ui.submit('.join__form');

    expect(calls()).toEqual([]);
    expect(ui.text('.join__error')).toContain(ERR.appointment.invalid_waitlist_window);
  });

  it('Given_AlreadyRegistered_When_Submitted_Then_TheTranslatedRefusalIsShown', async () => {
    const { ui } = await open(
      patientApi().on(joinWaitlist, () => {
        throw problem(409, 'appointment.already_on_waitlist');
      }),
    );

    await ui.click('.join__open');
    await ui.submit('.join__form');

    expect(ui.text('.join__error')).toContain(ERR.appointment.already_on_waitlist);
    await ui.click('.join__cancel');
    expect(ui.el.querySelector('.join__form')).toBeNull();
  });

  it('Given_AVisitor_When_Asking_Then_SignInReturnsToTheCurrentPage', async () => {
    const { ui } = await open();
    const auth = TestBed.inject(AuthService);
    vi.spyOn(auth, 'isLoggedIn').mockReturnValue(false);
    const login = vi.spyOn(auth, 'login').mockImplementation(() => undefined);

    await ui.click('.join__open');

    expect(login).toHaveBeenCalledWith('/directory/professionals/p-1');
    expect(ui.el.querySelector('.join__form')).toBeNull();
  });

  it('Given_TheDependentsCannotBeRead_When_Asking_Then_ATranslatedErrorAndARetryNotAnIncompleteRegistration', async () => {
    let attempts = 0;
    const { ui } = await open(
      patientApi().on(listMyDependents, () => {
        if (++attempts === 1) {
          throw problem(503, 'gateway.upstream_unavailable');
        }
        return [];
      }),
    );

    await ui.click('.join__open');

    expect(ui.text('.join__error')).toContain(ERR.gateway.upstream_unavailable);
    expect(ui.el.querySelector('.join__incomplete')).toBeNull();
    await ui.click('.join__open');
    expect(ui.el.querySelector('.join__form')).not.toBeNull();
    expect(ui.el.querySelector('.join__error')).toBeNull();
  });

  describe('refus de consentement ou de profil (US-003 c1, US-005 c1)', () => {
    const refusing = (code: string, extensions: Record<string, unknown> = {}): FakeApi =>
      patientApi().on(joinWaitlist, () => {
        throw problem(409, code, undefined, extensions);
      });

    it('Given_NoConsent_When_Joining_Then_TheConsentsAreLinkedTheFormStaysAndARetryUsesANewKey', async () => {
      const { ui } = await open(refusing('appointment.consent_required'));

      await ui.click('.join__open');
      await ui.submit('.join__form');

      expect(ui.text('.refusal [role="alert"]')).toContain(ERR.appointment.consent_required);
      expect(ui.el.querySelector('a.refusal__consents')?.getAttribute('href')).toBe('/consents');
      expect(ui.el.querySelector('.join__error')).toBeNull();
      await ui.submit('.join__form');

      expect(calls()).toHaveLength(2);
      expect(calls()[1]['Idempotency-Key']).not.toBe(calls()[0]['Idempotency-Key']);
    });

    it('Given_AnIncompleteDependent_When_Joining_Then_TheirRecordIsLinkedAndARetryUsesANewKey', async () => {
      const { ui } = await open(
        refusing('appointment.profile_incomplete', { missingFields: ['firstName'] }).on(listMyDependents, () => [
          { id: 'child', firstName: 'Aya', lastName: 'Koné', legalRepresentative: true },
        ]),
      );

      await ui.click('.join__open');
      await ui.fill('.join__patient', 'child', 'change');
      await ui.submit('.join__form');

      expect(ui.text('.refusal__fields')).toContain(T.profile.fields.firstName);
      expect(ui.el.querySelector('a.refusal__dependent')).not.toBeNull();
      expect(ui.el.querySelector('a.refusal__profile')).toBeNull();
      await ui.submit('.join__form');

      expect(calls()[1]['Idempotency-Key']).not.toBe(calls()[0]['Idempotency-Key']);
    });
  });
});
