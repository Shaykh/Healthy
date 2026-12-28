import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { BookingConditions, getBookingConditions, getProfessionalPublicProfile, listAvailableSlots, listReferentials, ProfessionalPublicProfile, Slot } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { AUTH_CONFIG } from '@healthy/shared/auth';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { LeafletLoader } from '@healthy/shared/map';
import { abidjanDayKey, dayStartIso } from '@healthy/shared/ui';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR, SHARED, T } from '../../../testing/translations';
import { REDUCED_DATA_KEY, ReducedData } from '../../../core/reduced-data';
import { ProfessionalProfileComponent } from './professional-profile.component';

const CONDITIONS: BookingConditions = {
  professionalId: 'p-1', siteId: 's-1', actId: 'a-1', actLabel: 'Consultation', durationMinutes: 30, feeXof: 15000, depositXof: 0, paymentModes: ['on_site'], freeCancellationHours: 24,
};

const PROFILE: ProfessionalPublicProfile = {
  id: 'p-1',
  displayName: 'Dr Awa Kouassi',
  verified: true,
  profession: 'doctor',
  gender: 'female',
  specialties: ['pediatrics'],
  bio: 'Pédiatre depuis dix ans.',
  feeMinXof: 15000,
  acceptedPaymentMeans: ['on_site', 'online'],
  acts: [
    { id: 'a-1', label: 'Consultation', feeXof: 15000, durationMinutes: 30, depositXof: 5000, cmuCovered: true, establishmentId: 'e-1', onlineBooking: true },
    { id: 'a-2', label: 'Vaccination', feeXof: 20000, cmuCovered: false, onlineBooking: true },
  ],
  practiceSites: [
    { id: 's-1', name: 'Cabinet Yopougon', establishmentName: 'Clinique A', commune: 'yopougon', addressLine: 'Rue 1', location: { latitude: 5.3, longitude: -4.1 } },
    { id: 's-2', name: 'Cabinet Plateau', establishmentName: 'Clinique B', commune: 'plateau', landmark: 'Près de la poste' },
  ],
};

describe('ProfessionalProfileComponent (US-023, RG-025, RG-026, D1)', () => {
  let api: FakeApi;
  let screen: ScreenHarness;
  let routed: ComponentFixture<unknown>;

  /** Deux créneaux libres : au début de la fenêtre demandée (08:00) et le lendemain (09:00). */
  const slotsOf = (p: { from: string; actId: string }): Slot[] => [
    { id: 'sl-1', actId: p.actId, professionalId: 'p-1', siteId: 's-1', start: new Date(Date.parse(p.from) + 8 * 3600_000).toISOString(), end: new Date(Date.parse(p.from) + 8.5 * 3600_000).toISOString(), state: 'free' },
    { id: 'sl-2', actId: p.actId, professionalId: 'p-1', siteId: 's-1', start: new Date(Date.parse(p.from) + 33 * 3600_000).toISOString(), end: new Date(Date.parse(p.from) + 33.5 * 3600_000).toISOString(), state: 'free' },
  ];

  const open = async (
    handler: () => ProfessionalPublicProfile = () => PROFILE,
    slots: (p: { from: string; actId: string }) => Slot[] = slotsOf,
    conditions: (p: { siteId: string }) => BookingConditions = () => CONDITIONS,
  ): Promise<void> => {
    api = new FakeApi()
      .on(getProfessionalPublicProfile, handler)
      .on(listAvailableSlots, slots)
      .on(getBookingConditions, conditions)
      .on(listReferentials, (p: { kind: string }) => (p.kind === 'specialties' ? [{ code: 'pediatrics', label: 'Pediatrics' }] : p.kind === 'communes' ? [{ code: 'yopougon', label: 'Yopougon' }, { code: 'plateau', label: 'Plateau' }] : []));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'directory/professionals/:id', component: ProfessionalProfileComponent }, { path: 'search', children: [] }]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(new FakeNotifications()),
        { provide: AUTH_CONFIG, useValue: { enabled: false, url: '', realm: '', clientId: '' } },
        { provide: LeafletLoader, useValue: { load: () => Promise.reject(new Error('none')) } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/directory/professionals/p-1');
    routed = harness.fixture;
    screen = new ScreenHarness(harness.fixture);
    await screen.settle();
  };

  it('Given_APublishedProfessional_When_Opened_Then_TheRecordIsReadByTheRouteIdentifier', async () => {
    await open();

    expect(api.paramsOf(getProfessionalPublicProfile)).toEqual([{ professionalId: 'p-1' }]);
    expect(screen.text('h1')).toContain('Dr Awa Kouassi');
  });

  it('Given_AVerifiedProfessional_When_Opened_Then_TheVerifiedBadgeSpecialtiesAndBioAreShown', async () => {
    await open();

    expect(screen.el.querySelector('.professional__verified')).not.toBeNull();
    expect(screen.text('.professional__specialties')).toContain('Pediatrics');
    expect(screen.text('.professional__bio')).toContain('Pédiatre depuis dix ans.');
  });

  it('Given_AnUnverifiedProfessional_When_Opened_Then_NoVerifiedBadgeIsShown', async () => {
    await open(() => ({ ...PROFILE, verified: false }));

    expect(screen.el.querySelector('.professional__verified')).toBeNull();
  });

  it('Given_Acts_When_Opened_Then_EachActShowsDurationFeeDepositAndCmuCoverage', async () => {
    await open();

    const rows = screen.el.querySelectorAll('li.professional__act');
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('Consultation');
    expect(rows[0].textContent).toContain('30 min');
    expect(rows[0].textContent).toContain('15,000\u00a0FCFA');
    expect(rows[0].textContent).toContain('Deposit: 5,000\u00a0FCFA');
    expect(rows[0].textContent).toContain('Covered by the CMU');
    expect(rows[1].textContent).not.toContain('Deposit');
    expect(rows[1].textContent).not.toContain('Covered by the CMU');
    expect(screen.text('.professional__fee-from')).toContain('From 15,000\u00a0FCFA');
  });

  it('Given_TwoEstablishments_When_Opened_Then_BothSitesAreListed', async () => {
    await open();

    expect(screen.el.querySelectorAll('hy-site-card')).toHaveLength(2);
    expect(screen.text('.professional__sites')).toContain('Clinique A');
    expect(screen.text('.professional__sites')).toContain('Clinique B');
  });

  it('Given_PaymentMeans_When_Opened_Then_TheyAreTranslated', async () => {
    await open();

    expect(screen.text('.professional__payment')).toContain('On site');
    expect(screen.text('.professional__payment')).toContain('Online deposit');
  });

  const PROFILE_FN = (): ProfessionalPublicProfile => PROFILE;
  const SINGLE_ACT = (): ProfessionalPublicProfile => ({ ...PROFILE, acts: [PROFILE.acts![0]] });

  describe('créneaux (US-030, D10)', () => {
    beforeEach(() => localStorage.clear());
    afterEach(() => {
      localStorage.clear();
      vi.restoreAllMocks();
    });

    it('Given_SeveralActs_When_Opened_Then_NoSlotIsRequestedUntilAnActIsChosen', async () => {
      await open();

      expect(api.paramsOf(listAvailableSlots)).toEqual([]);
      expect(screen.text('.professional__choose-act')).toContain(T.directory.professional.chooseAct);
      expect(screen.el.querySelector('app-ui-slot-picker')).toBeNull();
    });

    it('Given_AnActChosen_When_Selected_Then_SevenDaysOfSlotsAreRequestedAndShown', async () => {
      await open();

      await screen.fill('select.professional__act-select', 'a-1', 'change');

      const [params] = api.paramsOf(listAvailableSlots) as { professionalId: string; actId: string; from: string; to: string }[];
      expect(params.professionalId).toBe('p-1');
      expect(params.actId).toBe('a-1');
      expect(params.from).toBe(dayStartIso(abidjanDayKey(new Date().toISOString())));
      expect(Date.parse(params.to) - Date.parse(params.from)).toBe(7 * 86_400_000);
      expect(screen.el.querySelectorAll('.slot-picker__day')).toHaveLength(7);
      expect(screen.el.querySelectorAll('.slot-picker__slot')).toHaveLength(1);
    });

    it('Given_OneAct_When_Opened_Then_ItIsChosenAndItsSlotsAreRequested', async () => {
      await open(SINGLE_ACT);

      expect((api.paramsOf(listAvailableSlots) as { actId: string }[]).map((p) => p.actId)).toEqual(['a-1']);
      expect(screen.el.querySelector('.professional__choose-act')).toBeNull();
    });

    it('Given_OneAct_When_Opened_Then_TheChosenActIsNamedWithoutAList', async () => {
      await open(SINGLE_ACT);

      expect(screen.el.querySelector('select.professional__act-select')).toBeNull();
      expect(screen.text('.professional__single-act').trim()).toBe(T.directory.professional.singleAct.replace('{{act}}', 'Consultation'));
    });

    it('Given_SeveralActs_When_Opened_Then_NoSingleActMentionIsShown', async () => {
      await open();

      expect(screen.el.querySelector('.professional__single-act')).toBeNull();
    });

    it('Given_ActsNotBookableOnline_When_Opened_Then_OnlyBookableActsAreOfferedForSlots', async () => {
      await open(() => ({ ...PROFILE, acts: [PROFILE.acts![0], { ...PROFILE.acts![1], onlineBooking: false }] }));

      expect(screen.text('.professional__acts')).toContain('Vaccination');
      expect(screen.el.querySelector('select.professional__act-select')).toBeNull();
      expect((api.paramsOf(listAvailableSlots) as { actId: string }[]).map((p) => p.actId)).toEqual(['a-1']);
    });

    it('Given_NoActBookableOnline_When_Opened_Then_NoSlotIsRequestedAndTheNoActMessageIsShown', async () => {
      await open(() => ({ ...PROFILE, acts: PROFILE.acts!.map((a) => ({ ...a, onlineBooking: false })) }));

      expect(screen.text('.professional__slots-none')).toContain(T.directory.professional.slotsNoAct);
      expect(api.paramsOf(listAvailableSlots)).toHaveLength(0);
    });

    it('Given_ReducedData_When_Opened_Then_ThreeDaysAreRequestedInsteadOfSeven', async () => {
      localStorage.setItem(REDUCED_DATA_KEY, 'true');
      await open(SINGLE_ACT);

      const [params] = api.paramsOf(listAvailableSlots) as { from: string; to: string }[];
      expect(Date.parse(params.to) - Date.parse(params.from)).toBe(3 * 86_400_000);
      expect(screen.el.querySelectorAll('.slot-picker__day')).toHaveLength(3);
    });

    it('Given_ASlot_When_Chosen_Then_ConditionsAreShownBeforeTheBookingLinkAndNothingIsBooked', async () => {
      await open(SINGLE_ACT);

      await screen.click('.slot-picker__slot');

      expect(screen.text('.professional__selected-slot')).toContain('08:00');
      expect(screen.text('.professional__conditions')).toContain('15,000\u00a0FCFA');
      expect(screen.text('.professional__conditions')).toContain('24');
      expect(screen.text('.professional__conditions')).toContain(T.appointments.onSite);
      expect(api.paramsOf(getBookingConditions)).toEqual([{ professionalId: 'p-1', siteId: 's-1', actId: 'a-1' }]);
      const href = screen.el.querySelector('a.professional__book')?.getAttribute('href') as string;
      const url = new URL(href, 'http://x');
      expect(url.pathname).toBe('/rendez-vous/reserver');
      expect(url.searchParams.get('professionalId')).toBe('p-1');
      expect(url.searchParams.get('siteId')).toBe('s-1');
      expect(url.searchParams.get('actId')).toBe('a-1');
      expect(url.searchParams.get('slotId')).toBe('sl-1');
      expect(url.searchParams.get('start')).toContain('T08:00');
      expect(screen.el.querySelector('.professional__sign-in')).toBeNull();
    });

    it('Given_OnlinePaymentProposed_When_ASlotIsChosen_Then_ModesAmountAndItsFateAreAnnounced', async () => {
      await open(SINGLE_ACT, slotsOf, () => ({
        ...CONDITIONS,
        paymentModes: ['online', 'on_site'],
        onlineAmountXof: 5000,
        onlineAmountKind: 'deposit',
        lateCancellationRefund: 'retained',
      }));

      await screen.click('.slot-picker__slot');

      const text = screen.text('.professional__conditions');
      expect(text).toContain(T.appointments.online.either);
      expect(text).toContain('Deposit to pay online: 5,000\u00a0FCFA');
      expect(text).toContain(T.appointments.online.depositNote);
      expect(text).toContain('the 5,000\u00a0FCFA deposit is kept');
    });

    it('Given_AVisitor_When_ASlotIsChosen_Then_TheSignInRequirementIsAnnounced', async () => {
      await open(SINGLE_ACT);
      vi.spyOn(TestBed.inject(AuthService), 'isLoggedIn').mockReturnValue(false);

      await screen.click('.slot-picker__slot');

      expect(screen.text('.professional__sign-in')).toContain(T.directory.professional.bookingSignIn);
    });

    it('Given_ASlotThatCannotBeBooked_When_Chosen_Then_TheSoonMessageReplacesTheLink', async () => {
      await open(SINGLE_ACT, slotsOf, () => {
        throw problem(409, 'appointment.not_bookable');
      });

      await screen.click('.slot-picker__slot');

      expect(screen.text('.professional__unavailable')).toContain(T.directory.professional.bookingUnavailable);
      expect(screen.el.querySelector('a.professional__book')).toBeNull();
    });

    it('Given_AConditionsFailure_When_ASlotIsChosen_Then_ATranslatedErrorAndNoLink', async () => {
      await open(SINGLE_ACT, slotsOf, () => {
        throw problem(503, 'gateway.upstream_unavailable');
      });

      await screen.click('.slot-picker__slot');

      expect(screen.text('.professional__conditions-error')).toContain(ERR.gateway.upstream_unavailable);
      expect(screen.el.querySelector('a.professional__book')).toBeNull();
    });

    it('Given_NoFreeSlotOnABookableSite_When_Opened_Then_TheWaitingListIsOffered', async () => {
      await open(SINGLE_ACT, () => []);

      expect(screen.el.querySelector('hy-waitlist-join')).not.toBeNull();
      expect(screen.el.querySelector('.professional__unavailable')).toBeNull();
    });

    it('Given_NoSiteBookableOnline_When_Opened_Then_TheSoonMessageAndNoWaitingList', async () => {
      await open(SINGLE_ACT, () => [], () => {
        throw problem(409, 'appointment.not_bookable');
      });

      expect(screen.text('.professional__unavailable')).toContain(T.directory.professional.bookingUnavailable);
      expect(screen.el.querySelector('hy-waitlist-join')).toBeNull();
    });

    it('Given_ConditionsUnreadable_When_NoSlot_Then_TheWaitingListStaysOffered', async () => {
      await open(SINGLE_ACT, () => [], () => {
        throw problem(503, 'gateway.upstream_unavailable');
      });

      expect(screen.el.querySelector('hy-waitlist-join')).not.toBeNull();
    });

    /** Réponse retenue jusqu'à `release`, pour la faire arriver après une action plus récente. */
    const held = (): { response: Promise<BookingConditions>; release: () => void } => {
      let release = (): void => undefined;
      const response = new Promise<BookingConditions>((resolve) => (release = () => resolve(CONDITIONS)));
      return { response, release };
    };

    it('Given_AnotherSlotChosen_When_TheFirstConditionsArriveLate_Then_TheyAreIgnored', async () => {
      const first = held();
      let reads = 0;
      const sameDay = (p: { from: string; actId: string }): Slot[] => {
        const [one] = slotsOf(p);
        return [one, { ...one, id: 'sl-3', start: new Date(Date.parse(one.start as string) + 3600_000).toISOString() }];
      };
      await open(SINGLE_ACT, sameDay, () => (++reads === 1 ? (first.response as unknown as BookingConditions) : { ...CONDITIONS, feeXof: 999 }));

      const slots = (): HTMLButtonElement[] => Array.from(screen.el.querySelectorAll('.slot-picker__slot'));
      slots()[0].click();
      await screen.settle();
      slots()[1].click();
      await screen.settle();
      first.release();
      await screen.settle();

      expect(screen.text('.professional__conditions')).toContain('999');
      expect(screen.text('.professional__conditions')).not.toContain('15,000');
    });

    it('Given_AStaleBookabilityCheck_When_TheWindowWasReadAgain_Then_ItIsIgnored', async () => {
      const first = held();
      let reads = 0;
      let windows = 0;
      await open(
        SINGLE_ACT,
        (p) => (++windows === 1 ? [] : slotsOf(p)),
        () => (++reads === 1 ? (first.response as unknown as BookingConditions) : CONDITIONS),
      );

      TestBed.inject(ReducedData).set(true);
      await screen.settle();
      first.release();
      await screen.settle();

      expect(screen.el.querySelector('hy-waitlist-join')).toBeNull();
      expect(screen.el.querySelectorAll('.slot-picker__slot').length).toBeGreaterThan(0);
    });

    it('Given_SitesOfSeveralEstablishments_When_NoSlot_Then_OnlyTheSitesOfTheActAreChecked', async () => {
      const sites = [
        { id: 's-1', name: 'A', establishmentId: 'e-1' },
        { id: 's-2', name: 'B', establishmentId: 'e-2' },
      ];
      await open(() => ({ ...SINGLE_ACT(), practiceSites: sites }), () => []);

      expect(api.paramsOf(getBookingConditions)).toEqual([{ professionalId: 'p-1', siteId: 's-1', actId: 'a-1' }]);
      expect(screen.el.querySelector('hy-waitlist-join')).not.toBeNull();
    });

    it('Given_AnActWithoutEstablishment_When_NoSlot_Then_EverySiteIsChecked', async () => {
      await open(() => ({ ...PROFILE, acts: [PROFILE.acts![1]] }), () => []);

      expect(api.paramsOf(getBookingConditions)).toHaveLength(2);
    });

    it('Given_NoPublishedSite_When_NoSlot_Then_TheWaitingListIsOffered', async () => {
      await open(() => ({ ...SINGLE_ACT(), practiceSites: undefined }), () => []);

      expect(api.paramsOf(getBookingConditions)).toEqual([]);
      expect(screen.el.querySelector('hy-waitlist-join')).not.toBeNull();
    });

    it('Given_NoSlotInTheWindow_When_Opened_Then_TheEmptyMessageIsShown', async () => {
      await open(SINGLE_ACT, () => []);

      expect(screen.text('.slot-picker__empty')).toContain(SHARED.ui.slotPicker.empty);
    });

    it('Given_TheDeviceIsOffline_When_Opened_Then_NoSlotIsRequestedAndAnOfflineMessageIsShown', async () => {
      vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
      await open(SINGLE_ACT);

      expect(api.paramsOf(listAvailableSlots)).toEqual([]);
      expect(screen.text('.professional__slots-offline')).toContain(T.directory.professional.slotsOffline);
      expect(screen.el.querySelector('app-ui-slot-picker')).toBeNull();
    });

    it('Given_TheConnectionDrops_When_Offline_Then_SlotsAreDroppedAndTheyReloadWhenBackOnline', async () => {
      await open(SINGLE_ACT);
      await screen.click('.slot-picker__slot');

      window.dispatchEvent(new Event('offline'));
      await screen.settle();
      expect(screen.el.querySelector('app-ui-slot-picker')).toBeNull();
      expect(screen.el.querySelector('.professional__selected-slot')).toBeNull();

      window.dispatchEvent(new Event('online'));
      await screen.settle();
      expect(screen.el.querySelector('app-ui-slot-picker')).not.toBeNull();
      expect(api.paramsOf(listAvailableSlots)).toHaveLength(2);
    });

    it('Given_ReducedDataIsTurnedOn_When_Opened_Then_TheWindowIsReadAgainOnThreeDays', async () => {
      await open(SINGLE_ACT);

      TestBed.inject(ReducedData).set(true);
      await screen.settle();

      const params = api.paramsOf(listAvailableSlots) as { from: string; to: string }[];
      expect(params).toHaveLength(2);
      expect(Date.parse(params[1].to) - Date.parse(params[1].from)).toBe(3 * 86_400_000);
    });

    it('Given_AnActUnchosen_When_TheEmptyChoiceIsSelected_Then_NoSlotIsRequestedAndTheHintReturns', async () => {
      await open();
      await screen.fill('select.professional__act-select', 'a-1', 'change');

      await screen.fill('select.professional__act-select', '', 'change');

      expect(api.paramsOf(listAvailableSlots)).toHaveLength(1);
      expect(screen.text('.professional__choose-act')).toContain(T.directory.professional.chooseAct);
    });

    it('Given_ASlotOnAnUnknownSite_When_Chosen_Then_OnlyTheTimeIsShown', async () => {
      await open(SINGLE_ACT, (p) => slotsOf(p).map((s) => ({ ...s, siteId: 'unknown' })));

      await screen.click('.slot-picker__slot');

      expect(screen.text('.professional__selected-slot')).toContain('08:00');
      expect(screen.text('.professional__selected-slot')).not.toContain('Cabinet');
    });

    it('Given_TwoActChoicesInARow_When_TheFirstAnswerArrivesLast_Then_OnlyTheLatestChoiceIsShown', async () => {
      let release: (slots: Slot[]) => void = () => undefined;
      let calls = 0;
      await open(PROFILE_FN, (p) => {
        calls += 1;
        return calls === 1 ? (new Promise<Slot[]>((resolve) => (release = resolve)) as unknown as Slot[]) : slotsOf(p);
      });
      await screen.fill('select.professional__act-select', 'a-1', 'change');
      await screen.fill('select.professional__act-select', 'a-2', 'change');

      release([{ id: 'stale', actId: 'a-1', start: new Date(Date.now() + 3_600_000).toISOString(), state: 'free' }]);
      await screen.settle();

      expect(screen.el.querySelectorAll('.slot-picker__slot')).toHaveLength(1);
      expect(screen.text('.slot-picker__slot')).toContain('08:00');
    });

    it('Given_TwoActChoicesInARow_When_TheFirstFailsLast_Then_NoErrorIsShown', async () => {
      let fail: (reason: unknown) => void = () => undefined;
      let calls = 0;
      await open(PROFILE_FN, (p) => {
        calls += 1;
        return calls === 1 ? (new Promise<Slot[]>((_, reject) => (fail = reject)) as unknown as Slot[]) : slotsOf(p);
      });
      await screen.fill('select.professional__act-select', 'a-1', 'change');
      await screen.fill('select.professional__act-select', 'a-2', 'change');

      fail(problem(500, 'common.internal'));
      await screen.settle();

      expect(screen.el.querySelector('.professional__slots-error')).toBeNull();
      expect(screen.el.querySelector('.slot-picker__slot')).not.toBeNull();
    });

    it('Given_ASlotsError_When_Opened_Then_ATranslatedMessageAndARetryAreShown', async () => {
      await open(SINGLE_ACT, () => {
        throw problem(400, 'appointment.invalid_slot_query');
      });

      expect(screen.text('.professional__slots-error')).toContain(ERR.appointment.invalid_slot_query);
      expect(screen.el.querySelector('.professional__slots-retry')).not.toBeNull();
    });

    describe('jours précédents et suivants (ANO-15-004)', () => {
      const DAY = 86_400_000;
      const today = (): string => dayStartIso(abidjanDayKey(new Date().toISOString()));
      const requests = () => api.paramsOf(listAvailableSlots) as { actId: string; from: string; to: string }[];

      it('Given_TheFirstWindow_When_NextDaysIsClicked_Then_TheFollowingSevenDaysAreRequestedAndPreviousBecomesAvailable', async () => {
        await open(SINGLE_ACT);
        expect(screen.el.querySelector<HTMLButtonElement>('.slot-picker__previous')?.disabled).toBe(true);

        await screen.click('.slot-picker__next');

        const params = requests();
        expect(params).toHaveLength(2);
        expect(Date.parse(params[1].from) - Date.parse(today())).toBe(7 * DAY);
        expect(Date.parse(params[1].to) - Date.parse(params[1].from)).toBe(7 * DAY);
        expect(screen.el.querySelector<HTMLButtonElement>('.slot-picker__previous')?.disabled).toBe(false);
      });

      it('Given_ASecondWindow_When_PreviousDaysIsClicked_Then_TheWindowReturnsToToday', async () => {
        await open(SINGLE_ACT);
        await screen.click('.slot-picker__next');

        await screen.click('.slot-picker__previous');

        expect(requests()[2].from).toBe(today());
      });

      it('Given_AChosenSlot_When_TheWindowMoves_Then_TheChoiceIsCleared', async () => {
        await open(SINGLE_ACT);
        await screen.click('.slot-picker__slot');
        expect(screen.el.querySelector('.professional__selected-slot')).not.toBeNull();

        await screen.click('.slot-picker__next');

        expect(screen.el.querySelector('.professional__selected-slot')).toBeNull();
      });

      it('Given_AWindowAhead_When_AnotherActIsChosen_Then_TheWindowReturnsToToday', async () => {
        await open();
        await screen.fill('select.professional__act-select', 'a-1', 'change');
        await screen.click('.slot-picker__next');

        await screen.fill('select.professional__act-select', 'a-2', 'change');

        expect(requests()[2]).toMatchObject({ actId: 'a-2', from: today() });
      });

      it('Given_ReducedData_When_NextDaysIsClicked_Then_TheWindowMovesByThreeDays', async () => {
        localStorage.setItem(REDUCED_DATA_KEY, 'true');
        await open(SINGLE_ACT);

        await screen.click('.slot-picker__next');

        expect(Date.parse(requests()[1].from) - Date.parse(today())).toBe(3 * DAY);
      });

      it('Given_TheLargestBookingHorizon_When_Reached_Then_NextDaysIsDisabled', async () => {
        await open(SINGLE_ACT);

        // 180 jours (horizon maximal d'un établissement, `bookingHorizonDays`) : 25 fenêtres de 7 jours, la 26e contient le 180e jour.
        for (let i = 0; i < 25; i++) {
          await screen.click('.slot-picker__next');
        }

        expect(Date.parse(requests().at(-1)!.from) - Date.parse(today())).toBe(175 * DAY);
        expect(screen.el.querySelector<HTMLButtonElement>('.slot-picker__next')?.disabled).toBe(true);
      });

      /** Sélecteur de créneaux de la fiche : ses sorties sont émises directement pour éprouver les bornes, que les boutons désactivés masquent. */
      const picker = (): { previousWindow: { emit(): void }; nextWindow: { emit(): void } } =>
        routed.debugElement.query(By.css('app-ui-slot-picker')).componentInstance;

      it('Given_TheFirstWindow_When_APreviousWindowIsRequestedAnyway_Then_NothingIsRequested', async () => {
        await open(SINGLE_ACT);

        picker().previousWindow.emit();
        await screen.settle();

        expect(requests()).toHaveLength(1);
      });

      it('Given_TheLargestBookingHorizon_When_ANextWindowIsRequestedAnyway_Then_NothingIsRequested', async () => {
        await open(SINGLE_ACT);
        for (let i = 0; i < 25; i++) {
          await screen.click('.slot-picker__next');
        }

        picker().nextWindow.emit();
        await screen.settle();

        expect(requests()).toHaveLength(26);
      });

      it('Given_AWindowThreeDaysAhead_When_ReducedDataIsTurnedOffAndPreviousDaysIsClicked_Then_TheWindowStopsAtToday', async () => {
        localStorage.setItem(REDUCED_DATA_KEY, 'true');
        await open(SINGLE_ACT);
        await screen.click('.slot-picker__next');
        TestBed.inject(ReducedData).set(false);
        await screen.settle();

        await screen.click('.slot-picker__previous');

        expect(requests().at(-1)!.from).toBe(today());
      });

      it('Given_AWindowThatHasBecomePast_When_TheSlotsAreReadAgain_Then_TheWindowStartsToday', async () => {
        await open(SINGLE_ACT);
        vi.useFakeTimers({ toFake: ['Date'] });
        try {
          // Page laissée ouverte : dix jours plus tard, la fenêtre d'origine est passée.
          vi.setSystemTime(Date.now() + 10 * DAY);

          TestBed.inject(ReducedData).set(true);
          await screen.settle();

          expect(requests().at(-1)!.from).toBe(today());
        } finally {
          vi.useRealTimers();
        }
      });
    });
  });

  it('Given_ANoActRecord_When_Opened_Then_AnEmptyMentionIsShown', async () => {
    await open(() => ({ ...PROFILE, acts: [], feeMinXof: undefined }));

    expect(screen.text('.professional__acts-empty')).toContain(T.directory.professional.actsEmpty);
  });

  it('Given_AMinimalRecord_When_Opened_Then_OptionalSectionsAreOmitted', async () => {
    await open(() => ({ id: 'p-1', displayName: 'Dr Seul' }));

    expect(screen.text('h1')).toContain('Dr Seul');
    expect(screen.el.querySelector('.professional__specialties')).toBeNull();
    expect(screen.el.querySelector('.professional__bio')).toBeNull();
    expect(screen.el.querySelector('.professional__payment')).toBeNull();
    expect(screen.el.querySelector('.professional__fee-from')).toBeNull();
    expect(screen.text('.professional__sites')).toContain(T.directory.professional.sitesEmpty);
  });

  it('Given_AnActWithoutDuration_When_Opened_Then_NoDurationIsShown', async () => {
    await open(() => ({ id: 'p-1', displayName: 'Dr', acts: [{ id: 'a', label: 'Soin', feeXof: 1000, onlineBooking: true }] }));

    expect(screen.text('li.professional__act')).not.toContain('min');
  });

  it('Given_AnUnpublishedRecord_When_Opened_Then_TheTranslatedNotFoundMessageAndABackLinkAreShown', async () => {
    await open(() => {
      throw problem(404, 'directory.not_found');
    });

    expect(screen.text('.professional__not-found')).toContain(ERR.directory.not_found);
    expect(screen.el.querySelector('a.professional__back')?.getAttribute('href')).toBe('/search');
    expect(screen.el.querySelector('h1.professional__title')).toBeNull();
  });

  it('Given_AServerError_When_Opened_Then_ARetryableErrorIsShown', async () => {
    await open(() => {
      throw problem(500, 'common.internal');
    });

    expect(screen.el.querySelector('.professional__error')).not.toBeNull();
    expect(screen.el.querySelector('.professional__not-found')).toBeNull();
  });

  it('Given_TheRecord_When_Opened_Then_FavoriteAndShareActionsAreOffered', async () => {
    await open();

    expect(screen.el.querySelector('hy-record-actions .record-actions__favorite')).not.toBeNull();
    expect(screen.el.querySelector('hy-record-actions .record-actions__share')).not.toBeNull();
  });
});
