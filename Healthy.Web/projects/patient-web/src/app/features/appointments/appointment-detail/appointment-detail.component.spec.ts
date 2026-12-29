import {
  cancelAppointment,
  getAppointment,
  getProfessionalPublicProfile,
  listAvailableSlots,
  listMyPayments,
  rescheduleAppointment,
} from '@healthy/shared/api';
import { abidjanDateLong, abidjanDayKey, addDays, dayStartIso } from '@healthy/shared/ui';

import { FakeTicker, provideFakeTicker } from '../../../testing/ticker';
import { appointment, inHours, openScreen, patientApi, PROFILE, Screen, slot } from '../../../testing/appointments';
import { FakeApi } from '../../../testing/fake-api';
import { problem } from '../../../testing/problem';
import { ERR, T } from '../../../testing/translations';
import { DIRECTORY_CONFIG } from '../../directory/directory-config';
import { AppointmentDetailComponent } from './appointment-detail.component';

const ROUTES = [{ path: 'rendez-vous/:id', component: AppointmentDetailComponent }];
const TOMORROW = addDays(abidjanDayKey(new Date().toISOString()), 1);
const FREE = `${TOMORROW}T10:00:00.000Z`;

/** Paiement réussi du rendez-vous et ses remboursements (montant, statut). */
const paymentsOf = (amountXof: number, ...refunds: [number, string][]) => ({
  items: [{ id: 'p-1', appointmentId: 'r-1', status: 'succeeded', amountXof, refunds: refunds.map(([part, status], i) => ({ id: `f-${i}`, amountXof: part, status })) }],
  totalCount: 1,
});

describe('AppointmentDetailComponent (US-035, US-036, US-038)', () => {
  let api: FakeApi;

  const api0 = (over: Parameters<typeof appointment>[0] = {}): FakeApi =>
    patientApi()
      .on(getAppointment, () => appointment(over))
      .on(getProfessionalPublicProfile, () => PROFILE)
      .on(listAvailableSlots, () => [slot('s-new', FREE)])
      .on(cancelAppointment, () => appointment({ ...over, status: 'cancelled', cancelledBy: 'patient' }))
      .on(rescheduleAppointment, () => appointment({ start: FREE, end: FREE }))
      .on(listMyPayments, () => paymentsOf(5000));

  const open = async (fake: FakeApi = api0()): Promise<Screen> => {
    api = fake;
    return openScreen(api, ROUTES, '/rendez-vous/r-1', [{ provide: DIRECTORY_CONFIG, useValue: { directionsUrl: '', publicBaseUrl: 'https://web.test' } }]);
  };

  afterEach(() => sessionStorage.clear());

  it('Given_AnUpcomingAppointment_When_Opened_Then_DetailFeePaymentAndActionsAreShown', async () => {
    const { ui } = await open();

    expect(ui.el.querySelector('app-ui-appointment-card')).not.toBeNull();
    expect(ui.text('.detail__fee')).toContain('15,000\u00a0FCFA');
    expect(ui.text('.detail__payment')).toContain(T.appointments.onSite);
    expect(ui.text('.detail__conditions')).not.toBe('');
    expect(ui.text('.detail__address')).toContain('Rue 12');
    for (const action of ['cancel', 'move', 'calendar', 'share']) {
      expect(ui.el.querySelector(`.detail__${action}`)).not.toBeNull();
    }
    expect(api.paramsOf(getAppointment)).toEqual([{ appointmentId: 'r-1' }]);
  });

  it('Given_AnAppointment_When_Opened_Then_ThePractitionerAndTheEstablishmentLinkToTheirProfiles', async () => {
    const { ui } = await open();

    expect(ui.el.querySelector('.appointment-card__practitioner a')?.getAttribute('href')).toBe('/directory/professionals/p-1');
    const site = ui.el.querySelector('.appointment-card__site a');
    expect(site?.getAttribute('href')).toBe('/directory/establishments/e-1');
    expect(site?.textContent).toContain('Clinique A');
    expect(site?.textContent).toContain('Cabinet Plateau');
  });

  it.each([
    ['site known', {}, 'Cabinet Plateau'],
    ['site unknown', { siteName: undefined }, undefined],
  ])('Given_NoReadableProfile_When_Opened_Then_TheSiteOfTheAppointmentIsShownOrNoLine (%s)', async (_label, over, expected) => {
    const { ui } = await open(
      api0(over).on(getProfessionalPublicProfile, () => {
        throw problem(404, 'directory.not_found');
      }),
    );

    expect(ui.el.querySelector('.appointment-card__site')?.textContent?.trim()).toBe(expected);
  });

  it.each([
    ['cancelled', { status: 'cancelled' as const }],
    ['past', { start: inHours(-2), end: inHours(-1) }],
  ])('Given_AClosedAppointment_When_Opened_Then_NoCancelNorMove (%s)', async (_label, over) => {
    const { ui } = await open(api0(over));

    expect(ui.el.querySelector('.detail__cancel')).toBeNull();
    expect(ui.el.querySelector('.detail__move')).toBeNull();
    expect(ui.el.querySelector('.detail__calendar')).toBeNull();
  });

  it('Given_AnEstablishmentCancellation_When_Opened_Then_ItSaysWhoCancelled', async () => {
    const { ui } = await open(api0({ status: 'cancelled', cancelledBy: 'establishment' }));

    expect(ui.text('.detail__cancelled-by')).toContain(T.appointments.detail.cancelledBy.establishment);
  });

  const REASON = '<b>Voyage</b> & empêchement';

  it('Given_ACancelledAppointmentWithAReason_When_Opened_Then_TheReasonIsShownAsPlainTextAndNeverStored', async () => {
    const { ui } = await open(api0({ status: 'cancelled', cancelledBy: 'establishment', cancellationReason: REASON }));

    expect(ui.text('.detail__cancellation-reason')).toContain(T.appointments.detail.cancellationReason);
    expect(ui.text('.detail__cancellation-reason')).toContain(REASON);
    expect(ui.el.querySelector('.detail__cancellation-reason b')).toBeNull();
    expect(JSON.stringify(sessionStorage)).not.toContain('Voyage');
  });

  it.each([
    ['cancelled without a reason', { status: 'cancelled' as const, cancellationReason: null }],
    ['not cancelled', { cancellationReason: 'Ignoré' }],
  ])('Given_NoReasonToShow_When_Opened_Then_NoReasonBlock (%s)', async (_label, over) => {
    const { ui } = await open(api0(over));

    expect(ui.el.querySelector('.detail__cancellation-reason')).toBeNull();
  });

  it('Given_ACancellationWithAReason_When_Confirmed_Then_TheDetailIsReadAgainToShowIt', async () => {
    let cancelled = false;
    const { ui } = await open(
      api0()
        .on(getAppointment, () => appointment(cancelled ? { status: 'cancelled', cancellationReason: 'Empêchement' } : {}))
        .on(cancelAppointment, () => {
          cancelled = true;
          return appointment({ status: 'cancelled' });
        }),
    );

    await ui.click('.detail__cancel');
    await ui.fill('.detail__reason', 'Empêchement');
    await ui.click('.detail__confirm-cancel');

    expect(ui.text('.detail__cancellation-reason')).toContain('Empêchement');
  });

  it('Given_AFailedReadAfterCancelling_When_Confirmed_Then_TheCancellationStillShows', async () => {
    let cancelled = false;
    const { ui } = await open(
      api0()
        .on(getAppointment, () => {
          if (cancelled) {
            throw problem(503, 'gateway.upstream_unavailable');
          }
          return appointment();
        })
        .on(cancelAppointment, () => {
          cancelled = true;
          return appointment({ status: 'cancelled' });
        }),
    );

    await ui.click('.detail__cancel');
    await ui.fill('.detail__reason', 'Empêchement');
    await ui.click('.detail__confirm-cancel');

    expect(ui.el.querySelector('.detail__cancel')).toBeNull();
    expect(ui.el.querySelector('.detail__error')).toBeNull();
    expect(ui.el.querySelector('.detail__action-error')).toBeNull();
  });

  it('Given_MinimalData_When_Opened_Then_NoEmptyLines', async () => {
    const { ui } = await open(
      api0({ amountXof: undefined, paymentMode: undefined, cancellableFreeUntil: undefined, professionalId: undefined }),
    );

    expect(ui.el.querySelector('.detail__fee')).toBeNull();
    expect(ui.el.querySelector('.detail__payment')).toBeNull();
    expect(ui.el.querySelector('.detail__conditions')).toBeNull();
    expect(ui.el.querySelector('.detail__share')).toBeNull();
  });

  it('Given_AnUnreadableProfile_When_Opened_Then_TheDetailStillShows', async () => {
    const { ui } = await open(
      api0().on(getProfessionalPublicProfile, () => {
        throw problem(404, 'directory.not_found');
      }),
    );

    expect(ui.el.querySelector('app-ui-appointment-card')).not.toBeNull();
    expect(ui.el.querySelector('.detail__address')).toBeNull();
  });

  it('Given_AnUnknownAppointment_When_Opened_Then_TheTranslatedMessageAndARetryAreShown', async () => {
    const { ui } = await open(
      api0().on(getAppointment, () => {
        throw problem(404, 'appointment.not_found');
      }),
    );

    expect(ui.text('.detail__error')).toContain(ERR.appointment.not_found);
    await ui.click('.detail__retry');
    expect(api.paramsOf(getAppointment)).toHaveLength(2);
  });

  it('Given_WithinTheFreeDelay_When_CancelIsOpened_Then_TheDeadlineAndNoMedicalHintAreShown', async () => {
    const { ui, notifications } = await open();

    await ui.click('.detail__cancel');

    expect(ui.text('.detail__cancel-panel')).toContain(T.appointments.detail.reasonHint);
    expect(ui.el.querySelector('.detail__late-warning')).toBeNull();
    expect((ui.el.querySelector('.detail__reason') as HTMLTextAreaElement).maxLength).toBe(500);
    await ui.fill('.detail__reason', '  Empêchement  ');
    await ui.click('.detail__confirm-cancel');

    expect(api.paramsOf(cancelAppointment)).toEqual([{ appointmentId: 'r-1', body: { reason: 'Empêchement' } }]);
    expect(notifications.summaries('success')).toContain(T.appointments.detail.cancelled);
    expect(ui.el.querySelector('.detail__cancel')).toBeNull();
    expect(ui.el.querySelector('.detail__cancel-panel')).toBeNull();
  });

  it('Given_PastTheFreeDelay_When_CancelIsOpened_Then_AWarningIsShownAndNoReasonIsSentWhenEmpty', async () => {
    const { ui } = await open(api0({ start: inHours(3), end: inHours(3.5), cancellableFreeUntil: inHours(-21) }));

    await ui.click('.detail__cancel');

    expect(ui.el.querySelector('.detail__late-warning')).not.toBeNull();
    await ui.click('.detail__confirm-cancel');
    expect(api.paramsOf(cancelAppointment)).toEqual([{ appointmentId: 'r-1', body: {} }]);
  });

  it('Given_ARefusedCancellation_When_Confirmed_Then_TheTranslatedReasonIsShownAndThePanelCanBeClosed', async () => {
    const { ui } = await open(
      api0().on(cancelAppointment, () => {
        throw problem(409, 'appointment.invalid_transition');
      }),
    );

    await ui.click('.detail__cancel');
    await ui.click('.detail__confirm-cancel');

    expect(ui.text('.detail__action-error')).toContain(ERR.appointment.invalid_transition);
    await ui.click('.detail__close-panel');
    expect(ui.el.querySelector('.detail__cancel-panel')).toBeNull();
  });

  it('Given_AMove_When_ASlotIsChosenAndConfirmed_Then_TheAppointmentIsRescheduledForTheSamePractitionerAndAct', async () => {
    const { ui, notifications } = await open();

    await ui.click('.detail__move');
    await ui.click('.slot-picker__slot');
    expect(ui.text('.detail__new-slot')).toContain(abidjanDateLong(FREE, 'en'));
    await ui.click('.detail__confirm-move');

    const call = api.paramsOf(rescheduleAppointment)[0] as { appointmentId: string; 'Idempotency-Key': string; body: unknown };
    expect(call.appointmentId).toBe('r-1');
    expect(call['Idempotency-Key']).toBeTruthy();
    expect(call.body).toEqual({ newSlot: { professionalId: 'p-1', siteId: 's-1', actId: 'a-1', start: FREE, slotId: 's-new' } });
    expect(notifications.summaries('success')).toContain(T.appointments.detail.moved);
    expect(ui.el.querySelector('.detail__move-panel')).toBeNull();
    const slots = api.paramsOf(listAvailableSlots)[0] as { professionalId: string; actId: string; from: string; to: string };
    expect(slots.professionalId).toBe('p-1');
    expect(slots.actId).toBe('a-1');
    expect(slots.to).toBe(dayStartIso(addDays(abidjanDayKey(slots.from), 7)));
  });

  it('Given_TheTargetSlotWasTaken_When_Moving_Then_AlternativesAreOfferedAndTheInitialAppointmentStays', async () => {
    const other = `${TOMORROW}T11:00:00.000Z`;
    let attempts = 0;
    const { ui } = await open(
      api0().on(rescheduleAppointment, () => {
        attempts += 1;
        if (attempts === 1) {
          throw problem(409, 'appointment.slot_unavailable', undefined, { alternatives: [slot('s-alt', other)] });
        }
        return appointment({ start: other });
      }),
    );

    await ui.click('.detail__move');
    await ui.click('.slot-picker__slot');
    await ui.click('.detail__confirm-move');

    expect(ui.text('.detail__taken')).toContain(ERR.appointment.slot_unavailable);
    expect(ui.text('.detail__taken')).toContain(T.appointments.detail.unchanged);
    // ANO-16-009 : encadré coloré entre le sélecteur et le bouton, avec le focus ; en haut du panneau, il restait hors de l'écran.
    const taken = ui.el.querySelector('.detail__taken') as HTMLElement;
    expect(taken.closest('.hy-notice')?.getAttribute('data-severity')).toBe('warning');
    expect(ui.el.querySelector('app-ui-slot-picker')!.compareDocumentPosition(taken) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(document.activeElement).toBe(taken);
    await ui.click('.detail__alternative');
    await ui.click('.detail__confirm-move');

    const calls = api.paramsOf(rescheduleAppointment) as { 'Idempotency-Key': string; body: { newSlot: { slotId: string } } }[];
    expect(calls[1].body.newSlot.slotId).toBe('s-alt');
    expect(calls[1]['Idempotency-Key']).not.toBe(calls[0]['Idempotency-Key']);
  });

  it.each(['cancel', 'move'])('Given_TheDetail_When_The%sPanelOpens_Then_ItsTitleTakesTheFocusSoItIsOnScreen', async (panel) => {
    const { ui } = await open(api0().on(getAppointment, () => appointment()));

    const scrolled: [Element, unknown][] = [];
    const original = Element.prototype.scrollIntoView;
    Element.prototype.scrollIntoView = function (this: Element, options?: unknown) {
      scrolled.push([this, options]);
    };
    try {
      await ui.click(`.detail__${panel}`);
    } finally {
      Element.prototype.scrollIntoView = original;
    }

    expect(document.activeElement).toBe(ui.el.querySelector(`.detail__${panel}-panel h2`));
    // Le panneau est amené en haut de l'écran : le sort de la somme se lit sans défiler.
    expect(scrolled).toEqual([[ui.el.querySelector(`.detail__${panel}-panel`), { block: 'start' }]]);
  });

  it('Given_ThePanelClosedWhileSlotsReload_When_TheSlotWasTaken_Then_NoMessageIsShownAfterwards', async () => {
    let release: (slots: unknown[]) => void = () => undefined;
    let reads = 0;
    const { ui } = await open(
      api0()
        .on(listAvailableSlots, () => (++reads === 1 ? [slot('s-new', FREE)] : new Promise<unknown[]>((resolve) => (release = resolve))))
        .on(rescheduleAppointment, () => {
          throw problem(409, 'appointment.slot_unavailable');
        }),
    );

    await ui.click('.detail__move');
    await ui.click('.slot-picker__slot');
    await ui.click('.detail__confirm-move');
    await ui.click('.detail__close-panel');
    release([]);
    await ui.settle();

    expect(ui.el.querySelector('.detail__taken')).toBeNull();
    expect(ui.el.querySelector('.detail__move')).not.toBeNull();
  });

  it('Given_TheMoveWindow_When_Navigated_Then_ItStaysWithinBoundsAndSlotErrorsAreRetryable', async () => {
    let fail = true;
    const { ui } = await open(
      api0().on(listAvailableSlots, () => {
        if (fail) {
          fail = false;
          throw problem(503, 'gateway.upstream_unavailable');
        }
        return [];
      }),
    );

    await ui.click('.detail__move');
    expect(ui.text('.detail__slots-error')).toContain(ERR.gateway.upstream_unavailable);
    await ui.click('.detail__slots-retry');
    expect((ui.el.querySelector('.slot-picker__previous') as HTMLButtonElement).disabled).toBe(true);
    await ui.click('.slot-picker__next');
    await ui.click('.slot-picker__previous');

    const froms = (api.paramsOf(listAvailableSlots) as { from: string }[]).map((p) => p.from);
    expect(froms).toHaveLength(4);
    expect(froms[2]).not.toBe(froms[3]);
    await ui.click('.detail__close-panel');
    expect(ui.el.querySelector('.detail__move-panel')).toBeNull();
  });

  it('Given_ARefusedMove_When_Confirmed_Then_TheTranslatedErrorIsShown', async () => {
    const { ui } = await open(
      api0().on(rescheduleAppointment, () => {
        throw problem(409, 'appointment.patient_overlap');
      }),
    );

    await ui.click('.detail__move');
    await ui.click('.slot-picker__slot');
    await ui.click('.detail__confirm-move');

    expect(ui.text('.detail__action-error')).toContain(ERR.appointment.patient_overlap);
  });

  it('Given_AConfirmedAppointment_When_AddedToTheCalendar_Then_TheFileHasNoActNorReason', async () => {
    const blobs: Blob[] = [];
    URL.createObjectURL = vi.fn((b: Blob) => {
      blobs.push(b);
      return 'blob:x';
    });
    URL.revokeObjectURL = vi.fn();
    let name = '';
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      name = this.download;
    });
    const { ui } = await open();

    await ui.click('.detail__calendar');

    const ics = (await blobs[0].text()).replace(/\r\n /g, '');
    expect(name).toBe('rendez-vous-RV-7K2.ics');
    expect(ics).toContain(`SUMMARY:${T.appointments.calendar.title}`);
    expect(ics).toContain('DESCRIPTION:Dr Awa Kouassi');
    expect(ics).toContain('LOCATION:Cabinet Plateau\\, Rue 12');
    expect(ics).not.toContain('Consultation');
    click.mockRestore();
  });

  it('Given_AShare_When_Clicked_Then_TheProfileLinkIsCopiedNotTheAppointment', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText } });
    const { ui, notifications } = await open();

    await ui.click('.detail__share');

    expect(writeText).toHaveBeenCalledWith('https://web.test/directory/professionals/p-1');
    writeText.mockRejectedValueOnce(new Error('denied'));
    await ui.click('.detail__share');
    expect(notifications.summaries('error')).toHaveLength(1);
  });

  it('Given_NoConsent_When_Moving_Then_TheConsentsAreLinkedTheChosenSlotStaysAndARetryUsesANewKey', async () => {
    const { ui } = await open(
      api0().on(rescheduleAppointment, () => {
        throw problem(409, 'appointment.consent_required');
      }),
    );

    await ui.click('.detail__move');
    await ui.click('.slot-picker__slot');
    await ui.click('.detail__confirm-move');

    expect(ui.text('.refusal [role="alert"]')).toContain(ERR.appointment.consent_required);
    expect(ui.el.querySelector('a.refusal__consents')?.getAttribute('href')).toBe('/consents');
    expect(ui.text('.detail__new-slot')).toContain(abidjanDateLong(FREE, 'en'));
    expect(ui.el.querySelector('.detail__action-error')).toBeNull();
    await ui.click('.detail__confirm-move');

    const calls = api.paramsOf(rescheduleAppointment) as { 'Idempotency-Key': string }[];
    expect(calls).toHaveLength(2);
    expect(calls[1]['Idempotency-Key']).not.toBe(calls[0]['Idempotency-Key']);
  });

  describe('paiement en ligne (US-035, US-036, D10)', () => {
    const paid = { paymentMode: 'online', onlineAmountXof: 5000, onlineAmountKind: 'deposit' as const };
    const awaiting = { ...paid, status: 'pending_payment' as const, holdRemainingSeconds: 600 };

    it('Given_APendingPayment_When_Opened_Then_PayIsOfferedAndCancelButNotMove', async () => {
      const { ui } = await open(api0(awaiting));

      expect(ui.el.querySelector('.detail__pay')?.getAttribute('href')).toBe('/rendez-vous/r-1/paiement');
      expect(ui.text('.detail__online')).toContain('5,000\u00a0FCFA');
      expect(ui.el.querySelector('.detail__cancel')).not.toBeNull();
      expect(ui.el.querySelector('.detail__move')).toBeNull();
      expect(ui.el.querySelector('.detail__calendar')).toBeNull();

      await ui.click('.detail__cancel');
      expect(ui.text('.detail__fate')).toContain(T.appointments.online.cancelPending);
    });

    it.each([
      ['in time, deposit', {}, 'You will be fully refunded (5,000\u00a0FCFA).'],
      ['late, deposit', { cancellableFreeUntil: inHours(-1) }, '5,000\u00a0FCFA deposit will not be refunded'],
      ['late, full fee', { cancellableFreeUntil: inHours(-1), onlineAmountKind: 'full_fee' as const }, 'even after the free cancellation window'],
    ])('Given_APaidAppointment_When_Cancelling_Then_TheExactFateIsAnnounced (%s)', async (_label, over, expected) => {
      const { ui } = await open(api0({ ...paid, ...over }));

      await ui.click('.detail__cancel');

      expect(ui.text('.detail__fate')).toContain(expected);
      expect(ui.el.querySelector('.detail__cancel-panel .detail__late-warning')).toBeNull();
    });

    it.each([
      ['in time, part refunded', {}, [[5000, 'succeeded']], 'You will be refunded the remaining 10,000\u00a0FCFA.'],
      ['in time, refund in progress', {}, [[5000, 'pending']], 'You will be refunded the remaining 10,000\u00a0FCFA.'],
      ['late, full fee', { cancellableFreeUntil: inHours(-1), onlineAmountKind: 'full_fee' as const }, [[5000, 'succeeded']], 'You will be refunded the remaining 10,000\u00a0FCFA.'],
      ['late, deposit', { cancellableFreeUntil: inHours(-1) }, [[5000, 'succeeded']], 'the 10,000\u00a0FCFA of the deposit not yet refunded will be kept'],
      ['all refunded', {}, [[5000, 'succeeded'], [10000, 'requested']], 'no further refund'],
    ])('Given_AnEarlierRefund_When_Cancelling_Then_OnlyTheRestIsAnnounced (%s)', async (_label, over, refunds, expected) => {
      const { ui } = await open(api0({ ...paid, onlineAmountXof: 15000, ...over }).on(listMyPayments, () => paymentsOf(15000, ...(refunds as [number, string][]))));

      await ui.click('.detail__cancel');

      expect(ui.text('.detail__fate')).toContain(expected);
      expect(ui.text('.detail__fate')).not.toContain('15,000');
    });

    it('Given_AFailedRefund_When_Cancelling_Then_TheWholeAmountIsStillAnnounced', async () => {
      const { ui } = await open(api0(paid).on(listMyPayments, () => paymentsOf(5000, [5000, 'failed'])));

      await ui.click('.detail__cancel');

      expect(ui.text('.detail__fate')).toContain('You will be fully refunded (5,000\u00a0FCFA).');
    });

    it.each([
      ['refunded payment', [{ id: 'p-1', status: 'refunded', amountXof: 5000, refunds: [{ id: 'f-1', amountXof: 5000, status: 'succeeded' }] }], 'no further refund'],
      ['no collected payment', [{ id: 'p-1', status: 'failed', amountXof: 5000, refunds: [] }], 'not yet refunded will be refunded'],
    ])('Given_ThePaymentStatus_When_Cancelling_Then_TheFateFollowsIt (%s)', async (_label, items, expected) => {
      const { ui } = await open(api0(paid).on(listMyPayments, () => ({ items, totalCount: items.length })));

      await ui.click('.detail__cancel');

      expect(ui.text('.detail__fate')).toContain(expected);
    });

    it.each([
      ['in time', {}, 'not yet refunded will be refunded'],
      ['late, deposit', { cancellableFreeUntil: inHours(-1) }, 'your deposit will not be refunded'],
    ])('Given_UnreadablePayments_When_Cancelling_Then_NoAmountIsAnnounced (%s)', async (_label, over, expected) => {
      const { ui } = await open(
        api0({ ...paid, ...over }).on(listMyPayments, () => {
          throw problem(503, 'gateway.upstream_unavailable');
        }),
      );

      await ui.click('.detail__cancel');

      expect(ui.text('.detail__fate')).toContain(expected);
      expect(ui.text('.detail__fate')).not.toContain('5,000');
    });

    it.each([
      ['deposit', T.appointments.online.lateMoveDeposit],
      ['full_fee', T.appointments.online.lateMoveFull],
    ] as const)('Given_ALatePaidAppointment_When_Moving_Then_ThePaymentIsDeferredAndTheWindowStaysClosed (%s)', async (kind, message) => {
      const { ui } = await open(api0({ ...paid, onlineAmountKind: kind, cancellableFreeUntil: inHours(-1) }));

      await ui.click('.detail__move');

      expect(ui.text('.detail__move-panel')).toContain(T.appointments.online.moveDeferred);
      expect(ui.text('.detail__fate')).toContain(message.replace('{{amount}}', '5,000\u00a0FCFA'));
    });

    it('Given_AnExpiredAppointment_When_Opened_Then_ItSaysSoAndLinksToThePayment', async () => {
      const { ui } = await open(api0({ ...paid, status: 'expired' }));

      expect(ui.text('.detail__expired')).toContain(T.appointments.online.holdExpired);
      expect(ui.el.querySelector('.detail__see-payment')).not.toBeNull();
      expect(ui.el.querySelector('.detail__cancel')).toBeNull();
    });
  });

  describe('retenue en cours (D4, D17)', () => {
    const awaiting = { status: 'pending_payment' as const, paymentMode: 'online', onlineAmountXof: 5000, holdRemainingSeconds: 2 };
    let ticker: FakeTicker;
    const openHeld = async (fake: FakeApi): Promise<Screen> => {
      api = fake;
      ticker = new FakeTicker();
      return openScreen(api, ROUTES, '/rendez-vous/r-1', [
        { provide: DIRECTORY_CONFIG, useValue: { directionsUrl: '', publicBaseUrl: 'https://web.test' } },
        provideFakeTicker(ticker),
      ]);
    };

    it('Given_AHold_When_ItRunsOut_Then_TheAppointmentIsReadAgain', async () => {
      const screen = await openHeld(api0(awaiting));
      expect(screen.ui.text('.detail__countdown')).toContain('0:02');

      api.on(getAppointment, () => appointment({ ...awaiting, status: 'expired', holdRemainingSeconds: undefined }));
      await ticker.advance(2000, () => screen.ui.settle());

      expect(screen.ui.el.querySelector('.detail__expired')).not.toBeNull();
      expect(screen.ui.el.querySelector('.detail__countdown')).toBeNull();
    });

    it('Given_AHoldAndALostConnection_When_ItRunsOut_Then_TheStateShownIsKept', async () => {
      const screen = await openHeld(api0(awaiting));
      api.on(getAppointment, () => {
        throw problem(503, 'common.internal');
      });

      await ticker.advance(2000, () => screen.ui.settle());

      expect(screen.ui.el.querySelector('.detail__pay')).not.toBeNull();
    });

    it('Given_AHold_When_TheScreenIsLeft_Then_TheCountdownStops', async () => {
      const screen = await openHeld(api0(awaiting));

      await screen.harness.navigateByUrl('/elsewhere');
      await screen.ui.settle();

      expect(ticker.size).toBe(0);
    });
  });
});
