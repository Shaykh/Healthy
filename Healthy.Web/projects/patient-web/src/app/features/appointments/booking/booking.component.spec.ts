import { TestBed } from '@angular/core/testing';

import {
  bookAppointment,
  BookingInput,
  getBookingConditions,
  getProfessionalPublicProfile,
  getWaitlistOffer,
  listMyDependents,
  WaitlistOffer,
} from '@healthy/shared/api';
import { abidjanDateLong } from '@healthy/shared/ui';

import { BookingPeople } from '../../../core/booking-people';

import { appointment, CONDITIONS, inHours, openScreen, patientApi, PROFILE, Screen, slot } from '../../../testing/appointments';
import { FakeApi } from '../../../testing/fake-api';
import { problem } from '../../../testing/problem';
import { ERR, T } from '../../../testing/translations';
import { BookingComponent } from './booking.component';

const START = inHours(72);
const URL = `/rendez-vous/reserver?professionalId=p-1&siteId=s-1&actId=a-1&slotId=s-a&start=${encodeURIComponent(START)}`;
const ROUTES = [
  { path: 'rendez-vous/reserver', component: BookingComponent },
  { path: 'rendez-vous/offre/:offerId', component: BookingComponent },
];
const OFFER: WaitlistOffer = {
  id: 'o-1',
  entryId: 'w-1',
  patientId: 'child',
  slot: { professionalId: 'p-1', siteId: 's-1', actId: 'a-1', slotId: 's-offer', start: START },
  end: START,
  expiresAt: inHours(0.5),
  professionalDisplayName: 'Dr Awa Kouassi',
  siteName: 'Cabinet Plateau',
  actLabel: 'Consultation',
};

describe('BookingComponent : récapitulatif et confirmation (US-031, US-032)', () => {
  let api: FakeApi;

  const api0 = (): FakeApi =>
    patientApi()
      .on(getProfessionalPublicProfile, () => PROFILE)
      .on(getBookingConditions, () => CONDITIONS)
      .on(bookAppointment, () => appointment());

  const open = async (url = URL, fake: FakeApi = api0()): Promise<Screen> => {
    api = fake;
    return openScreen(api, ROUTES, url);
  };
  const bodies = (): { 'Idempotency-Key': string; body: BookingInput }[] =>
    api.paramsOf(bookAppointment) as { 'Idempotency-Key': string; body: BookingInput }[];

  afterEach(() => sessionStorage.clear());

  it('Given_AChoice_When_Opened_Then_TheSummaryShowsPatientPractitionerPlaceTimeFeeAndConditions', async () => {
    const { ui } = await open();

    expect(ui.text('.booking__practitioner')).toContain('Dr Awa Kouassi');
    expect(ui.text('.booking__place')).toContain('Cabinet Plateau');
    expect(ui.text('.booking__place')).toContain('Rue 12');
    expect(ui.text('.booking__when')).toContain(abidjanDateLong(START, 'en'));
    expect(ui.text('.booking__fee')).toContain('15,000\u00a0FCFA');
    expect(ui.text('.booking__payment')).toContain(T.appointments.onSite);
    expect(ui.text('.booking__cancellation')).toContain('24');
    const options = Array.from(ui.el.querySelectorAll('.booking__patient option')).map((o) => o.textContent?.trim());
    expect(options).toHaveLength(2);
    expect(options[1]).toContain('Aya Koné');
    expect(api.paramsOf(getBookingConditions)).toEqual([{ professionalId: 'p-1', siteId: 's-1', actId: 'a-1' }]);
  });

  it('Given_MySelf_When_Confirmed_Then_BookedOnSiteWithoutPatientIdAndTheDetailIsOpened', async () => {
    const { ui, router, notifications } = await open();

    await ui.click('.booking__confirm');

    expect(bodies()[0].body).toEqual({ professionalId: 'p-1', siteId: 's-1', actId: 'a-1', start: START, slotId: 's-a', paymentMode: 'on_site' });
    expect(bodies()[0]['Idempotency-Key']).toBeTruthy();
    expect(router.url).toBe('/rendez-vous/r-1');
    expect(notifications.summaries('success')[0]).toContain('RV-7K2');
  });

  it('Given_ADependent_When_Chosen_Then_TheirIdIsSent', async () => {
    const { ui } = await open();

    await ui.fill('.booking__patient', 'child', 'change');
    await ui.click('.booking__confirm');

    expect(bodies()[0].body.patientId).toBe('child');
  });

  it('Given_ANetworkCut_When_RetriedThenTheChoiceChanges_Then_TheKeyIsKeptThenRenewed', async () => {
    let attempts = 0;
    const { ui } = await open(
      URL,
      api0().on(bookAppointment, () => {
        attempts += 1;
        if (attempts < 3) {
          throw problem(0, '');
        }
        return appointment();
      }),
    );

    await ui.click('.booking__confirm');
    expect(ui.text('.booking__action-error')).toContain('Network');
    await ui.click('.booking__confirm');
    await ui.fill('.booking__patient', 'child', 'change');
    await ui.click('.booking__confirm');

    const keys = bodies().map((b) => b['Idempotency-Key']);
    expect(keys[1]).toBe(keys[0]);
    expect(keys[2]).not.toBe(keys[0]);
  });

  it('Given_TheSlotWasJustTaken_When_Confirmed_Then_TheNextSlotsAreOfferedAndChoosable', async () => {
    const next = inHours(96);
    let attempts = 0;
    const { ui, router } = await open(
      URL,
      api0().on(bookAppointment, () => {
        attempts += 1;
        if (attempts === 1) {
          throw problem(409, 'appointment.slot_unavailable', undefined, { alternatives: [slot('s-b', next)] });
        }
        return appointment();
      }),
    );

    await ui.click('.booking__confirm');

    expect(ui.text('.booking__taken')).toContain(ERR.appointment.slot_unavailable);
    expect(ui.el.querySelector('.booking__confirm')).toBeNull();
    expect(ui.el.querySelectorAll('.booking__alternative')).toHaveLength(1);
    await ui.click('.booking__alternative');
    expect(router.url).toContain('slotId=s-b');
    expect(ui.text('.booking__when')).toContain(abidjanDateLong(next, 'en'));
    await ui.click('.booking__confirm');

    expect(bodies()[1].body.slotId).toBe('s-b');
    expect(bodies()[1].body.start).toBe(next);
    expect(bodies()[1]['Idempotency-Key']).not.toBe(bodies()[0]['Idempotency-Key']);
  });

  it('Given_TheSlotWasTakenWithoutAlternatives_When_Confirmed_Then_AMessageSaysSo', async () => {
    const { ui } = await open(
      URL,
      api0().on(bookAppointment, () => {
        throw problem(409, 'appointment.slot_unavailable');
      }),
    );

    await ui.click('.booking__confirm');

    expect(ui.text('.booking__taken')).toContain(T.appointments.booking.noAlternative);
  });

  it.each([
    'too_many_upcoming',
    'patient_overlap',
    'not_bookable',
    'payment_mode_unavailable',
    'invalid_slot',
    'patient_not_found',
    'offer_taken',
    'offer_expired',
  ] as const)('Given_ARefusal_When_Confirmed_Then_TheTranslatedMessageIsShown (%s)', async (code) => {
    const { ui } = await open(
      URL,
      api0().on(bookAppointment, () => {
        throw problem(409, `appointment.${code}`);
      }),
    );

    await ui.click('.booking__confirm');

    expect(ui.text('.booking__action-error')).toContain(ERR.appointment[code]);
  });

  it('Given_NotBookableConditions_When_Opened_Then_TheReasonIsShownAndNothingCanBeConfirmed', async () => {
    const { ui } = await open(
      URL,
      api0().on(getBookingConditions, () => {
        throw problem(409, 'appointment.not_bookable');
      }),
    );

    expect(ui.text('.booking__error')).toContain(ERR.appointment.not_bookable);
    expect(ui.el.querySelector('.booking__confirm')).toBeNull();
  });

  it('Given_ALoadFailure_When_Retried_Then_TheSummaryAppears', async () => {
    let attempts = 0;
    const { ui } = await open(
      URL,
      api0().on(getProfessionalPublicProfile, () => {
        attempts += 1;
        if (attempts === 1) {
          throw problem(503, 'gateway.upstream_unavailable');
        }
        return PROFILE;
      }),
    );

    await ui.click('.booking__retry');

    expect(ui.el.querySelector('.booking__confirm')).not.toBeNull();
  });

  it('Given_AnIncompleteAddress_When_Opened_Then_TheChoiceIsReportedAsMissing', async () => {
    const { ui } = await open('/rendez-vous/reserver?professionalId=p-1');

    expect(ui.text('.booking__missing')).toContain(T.appointments.booking.missing);
    expect(api.paramsOf(getBookingConditions)).toEqual([]);
  });

  it('Given_AnOfferLink_When_Opened_Then_TheOfferedSlotForTheWaitingPersonIsBooked', async () => {
    const { ui } = await open('/rendez-vous/offre/o-1', api0().on(getWaitlistOffer, () => OFFER));

    expect(ui.text('.booking__offer-expiry')).not.toBe('');
    expect(ui.text('.booking__practitioner')).toContain('Dr Awa Kouassi');
    expect((ui.el.querySelector('.booking__patient') as HTMLSelectElement).value).toBe('child');
    await ui.click('.booking__confirm');

    expect(bodies()[0].body).toEqual({
      professionalId: 'p-1', siteId: 's-1', actId: 'a-1', start: START, slotId: 's-offer', patientId: 'child', paymentMode: 'on_site', waitlistOfferId: 'o-1',
    });
    expect(api.paramsOf(getWaitlistOffer)).toEqual([{ offerId: 'o-1' }]);
  });

  it.each([
    ['offer_expired', 409],
    ['offer_taken', 409],
    ['offer_not_found', 404],
  ] as const)('Given_AClosedOffer_When_Opened_Then_ItSaysSoAndNothingCanBeBooked (%s)', async (code, status) => {
    const { ui } = await open(
      '/rendez-vous/offre/o-1',
      api0().on(getWaitlistOffer, () => {
        throw problem(status, `appointment.${code}`);
      }),
    );

    expect(ui.text('.booking__error')).toContain(ERR.appointment[code]);
    expect(ui.el.querySelector('.booking__confirm')).toBeNull();
    expect(ui.el.querySelector('a.booking__appointments')).not.toBeNull();
  });

  it('Given_AnOfferWithoutPublishedNames_When_Opened_Then_TheNamesOfTheOfferAreShown', async () => {
    const { ui } = await open(
      '/rendez-vous/offre/o-1',
      api0()
        .on(getWaitlistOffer, () => OFFER)
        .on(getProfessionalPublicProfile, () => ({ id: 'p-1' })),
    );

    expect(ui.text('.booking__practitioner')).toContain('Dr Awa Kouassi');
    expect(ui.text('.booking__place')).toContain('Cabinet Plateau');
  });

  it('Given_AnOfferedSlotAlreadyTaken_When_AnAlternativeIsChosen_Then_ItIsBookedWithoutTheOfferAndTheLinkStays', async () => {
    let attempts = 0;
    const { ui, router } = await open(
      '/rendez-vous/offre/o-1',
      api0()
        .on(getWaitlistOffer, () => OFFER)
        .on(bookAppointment, () => {
          attempts += 1;
          if (attempts === 1) {
            throw problem(409, 'appointment.slot_unavailable', undefined, { alternatives: [slot('s-b', inHours(96))] });
          }
          return appointment();
        }),
    );

    await ui.click('.booking__confirm');
    await ui.click('.booking__alternative');

    expect(router.url).toBe('/rendez-vous/offre/o-1');
    expect(ui.el.querySelector('.booking__offer-expiry')).toBeNull();
    await ui.click('.booking__confirm');
    expect(bodies()[1].body.slotId).toBe('s-b');
    expect(bodies()[1].body.waitlistOfferId).toBeUndefined();
  });

  describe('refus de consentement ou de profil (US-003 c1, US-005 c1)', () => {
    const refusing = (code: string, extensions: Record<string, unknown> = {}): FakeApi =>
      api0().on(bookAppointment, () => {
        throw problem(409, code, undefined, extensions);
      });
    const href = (ui: Screen['ui'], selector: string): string | null | undefined => ui.el.querySelector(selector)?.getAttribute('href');

    it('Given_NoDataProcessingConsent_When_Confirmed_Then_TheAlertLinksToTheConsentsAndARetryUsesANewKey', async () => {
      const { ui } = await open(URL, refusing('appointment.consent_required'));

      await ui.click('.booking__confirm');

      expect(ui.text('.refusal [role="alert"]')).toContain(ERR.appointment.consent_required);
      expect(ui.text('.refusal')).toContain(T.appointments.refusal.consentRetry);
      expect(href(ui, 'a.refusal__consents')).toBe('/consents');
      expect(document.activeElement).toBe(ui.el.querySelector('.refusal__body'));
      expect(ui.el.querySelector('.booking__action-error')).toBeNull();
      await ui.click('.booking__confirm');

      expect(bodies()).toHaveLength(2);
      expect(bodies()[1]['Idempotency-Key']).not.toBe(bodies()[0]['Idempotency-Key']);
    });

    it('Given_MyIncompleteProfile_When_Confirmed_Then_TheMissingFieldsAndMyProfileAreShownAndARetryUsesANewKey', async () => {
      const { ui } = await open(URL, refusing('appointment.profile_incomplete', { missingFields: ['gender', 'dateOfBirth'] }));

      await ui.click('.booking__confirm');

      const fields = Array.from(ui.el.querySelectorAll('.refusal__fields li')).map((li) => li.textContent?.trim());
      expect(fields).toEqual([T.profile.fields.gender, T.profile.fields.dateOfBirth]);
      expect(href(ui, 'a.refusal__profile')).toBe('/profile');
      expect(ui.el.querySelector('a.refusal__dependent')).toBeNull();
      await ui.click('.booking__confirm');

      expect(bodies()[1]['Idempotency-Key']).not.toBe(bodies()[0]['Idempotency-Key']);
    });

    it('Given_AProfileNotKnownYet_When_Confirmed_Then_TheUserIsAskedToCheckAndRetry', async () => {
      const { ui } = await open(URL, refusing('appointment.profile_incomplete', { missingFields: [] }));

      await ui.click('.booking__confirm');

      expect(ui.text('.refusal [role="alert"]')).toContain(T.appointments.refusal.unknownProfile);
      expect(ui.el.querySelector('.refusal__fields')).toBeNull();
      expect(href(ui, 'a.refusal__profile')).toBe('/profile');
    });

    it('Given_AnIncompleteDependent_When_Confirmed_Then_OnlyTheirRecordIsOfferedAndTheChoiceIsKeptOnReturn', async () => {
      const fake = refusing('appointment.profile_incomplete', { missingFields: ['gender'] }).on(listMyDependents, () => [
        { id: 'child', firstName: 'Aya', lastName: 'Koné', legalRepresentative: true },
      ]);
      const { ui, router, harness } = await open(URL, fake);

      await ui.fill('.booking__patient', 'child', 'change');
      await ui.click('.booking__confirm');

      expect(ui.el.querySelector('a.refusal__profile')).toBeNull();
      expect(ui.text('a.refusal__dependent')).toContain(T.appointments.refusal.dependentLink);
      await ui.click('a.refusal__dependent');
      expect(router.url).toBe('/dependents');
      expect(TestBed.inject(BookingPeople).focusDependentId).toBe('child');
      expect(sessionStorage.length).toBe(0);

      await harness.navigateByUrl(URL);
      await ui.settle();
      expect((ui.el.querySelector('.booking__patient') as HTMLSelectElement).value).toBe('child');
    });

    it('Given_ARefusalForADependent_When_AnotherPersonIsChosen_Then_TheRefusalIsCleared', async () => {
      const { ui } = await open(URL, refusing('appointment.profile_incomplete', { missingFields: ['gender'] }));
      await ui.fill('.booking__patient', 'child', 'change');
      await ui.click('.booking__confirm');

      await ui.fill('.booking__patient', 'me', 'change');

      expect(ui.el.querySelector('.refusal')).toBeNull();
    });

    it('Given_ACarer_When_TheDependentIsIncomplete_Then_ItIsSaidThatOnlyALegalRepresentativeCanEdit', async () => {
      const { ui } = await open(URL, refusing('appointment.profile_incomplete', { missingFields: ['gender'] }));

      await ui.fill('.booking__patient', 'child', 'change');
      await ui.click('.booking__confirm');

      expect(ui.text('.refusal')).toContain(T.appointments.refusal.carer);
      expect(ui.text('a.refusal__dependent')).toContain(T.appointments.refusal.dependentView);
    });
  });

  describe('paiement en ligne (US-031 c2, D6, D17)', () => {
    const online = (over: Partial<typeof CONDITIONS> = {}) => ({
      ...CONDITIONS,
      paymentModes: ['online', 'on_site'] as ('online' | 'on_site')[],
      onlineAmountXof: 5000,
      onlineAmountKind: 'deposit' as const,
      lateCancellationRefund: 'retained' as const,
      ...over,
    });
    const openOnline = (conditions = online()) =>
      open(URL, api0().on(getBookingConditions, () => conditions).on(bookAppointment, () => appointment({ status: 'pending_payment', paymentMode: 'online' })));

    it('Given_BothModes_When_Opened_Then_NoneIsPreselectedAndTheAmountAndItsFateAreAnnouncedForOnline', async () => {
      const { ui } = await openOnline();

      expect(ui.el.querySelectorAll('input[type="radio"]:checked')).toHaveLength(0);
      expect(ui.text('.booking__amount')).toContain('5,000\u00a0FCFA');
      expect(ui.text('.booking__deposit-note')).toContain(T.appointments.online.depositNote);

      await ui.check('input[value="online"]', true);

      expect(ui.text('.booking__cancellation')).toContain('5,000\u00a0FCFA');
      expect(ui.text('.booking__cancellation')).toContain('deposit is kept');
      expect(ui.text('.booking__confirm')).toContain(T.appointments.online.confirm);
    });

    it('Given_OnlineChosen_When_Confirmed_Then_BookedOnlineAndThePaymentScreenIsOpened', async () => {
      const { ui, router } = await openOnline();

      await ui.check('input[value="online"]', true);
      await ui.click('.booking__confirm');

      expect(bodies()[0].body.paymentMode).toBe('online');
      expect(router.url).toBe('/rendez-vous/r-1/paiement');
    });

    it('Given_OnlineOnlyWithAFullFee_When_Opened_Then_NoChoiceAndTheFullRefundIsAnnounced', async () => {
      const { ui } = await openOnline(
        online({ paymentModes: ['online'], onlineAmountXof: 15000, onlineAmountKind: 'full_fee', lateCancellationRefund: 'refunded' }),
      );

      expect(ui.el.querySelector('input[type="radio"]')).toBeNull();
      expect(ui.text('.booking__payment')).toContain(T.appointments.online.onlineOnly);
      expect(ui.el.querySelector('.booking__deposit-note')).toBeNull();
      expect(ui.text('.booking__cancellation')).toContain('fully refunded');

      await ui.click('.booking__confirm');

      expect(bodies()[0].body.paymentMode).toBe('online');
    });

    it('Given_BothModesAndNoChoice_When_Confirmed_Then_AChoiceIsAskedAndNothingIsSent', async () => {
      const { ui } = await openOnline();

      await ui.click('.booking__confirm');

      expect(ui.text('.booking__action-error')).toContain(T.appointments.online.chooseMode);
      expect(ui.el.querySelector('.booking__action-error [role="alert"]')).not.toBeNull();
      expect(bodies()).toHaveLength(0);

      await ui.check('input[value="online"]', true);
      expect(ui.el.querySelector('.booking__action-error')).toBeNull();
    });

    it('Given_OnSiteChosen_When_Confirmed_Then_BookedOnSite', async () => {
      const { ui } = await open(URL, api0().on(getBookingConditions, () => online()));

      await ui.check('input[value="on_site"]', true);
      await ui.click('.booking__confirm');

      expect(bodies()[0].body.paymentMode).toBe('on_site');
    });
  });

  it('Given_ABookingLeftUnfinished_When_TheScreenIsLeft_Then_TheStoredIntentIsErased', async () => {
    const screen = await open(
      URL,
      api0().on(bookAppointment, () => {
        throw problem(503, 'common.internal');
      }),
    );
    await screen.ui.click('.booking__confirm');
    expect(sessionStorage.getItem('hy.patient.intent.book')).not.toBeNull();

    await screen.harness.navigateByUrl('/elsewhere');

    expect(sessionStorage.getItem('hy.patient.intent.book')).toBeNull();
  });
});
