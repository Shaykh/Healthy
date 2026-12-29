import { leaveWaitlist, listMyAppointments, listMyWaitlistEntries } from '@healthy/shared/api';

import { appointment, inHours, openScreen, patientApi, Screen } from '../../../testing/appointments';
import { FakeApi } from '../../../testing/fake-api';
import { problem } from '../../../testing/problem';
import { ERR, T } from '../../../testing/translations';
import { MyAppointmentsComponent } from './my-appointments.component';

const ROUTES = [{ path: 'rendez-vous', component: MyAppointmentsComponent }];
interface Query { scope: string; page: number; pageSize: number; patientId?: string }

describe('MyAppointmentsComponent (US-034, US-037)', () => {
  let api: FakeApi;

  const api0 = (): FakeApi =>
    patientApi()
      .on(listMyWaitlistEntries, () => [])
      .on(listMyAppointments, (p: Query) =>
        p.scope === 'upcoming'
          ? { items: [appointment(), appointment({ id: 'r-2', patientId: 'child', code: 'RV-C' })], page: 1, pageSize: 20, totalCount: 2 }
          : { items: [appointment({ id: 'r-3', status: 'cancelled', code: 'RV-P', start: inHours(-48) })], page: 1, pageSize: 20, totalCount: 1 },
      );

  const open = async (fake: FakeApi = api0()): Promise<Screen> => {
    api = fake;
    return openScreen(api, ROUTES, '/rendez-vous');
  };
  const queries = (): Query[] => api.paramsOf(listMyAppointments) as Query[];

  it('Given_AppointmentsOfTheAccount_When_Opened_Then_UpcomingThenPastGroupedByPerson', async () => {
    const { ui } = await open();

    const sections = Array.from(ui.el.querySelectorAll('section.mine__section'));
    expect(sections).toHaveLength(2);
    const upcoming = sections[0];
    expect(upcoming.querySelector('h2')?.textContent).toContain(T.appointments.mine.upcoming);
    expect(Array.from(upcoming.querySelectorAll('h3')).map((h) => h.textContent?.trim())).toEqual([T.appointments.me, 'Aya Koné']);
    expect(upcoming.querySelectorAll('app-ui-appointment-card')).toHaveLength(2);
    expect(upcoming.querySelector('a.mine__open')?.getAttribute('href')).toBe('/rendez-vous/r-1');
    expect(upcoming.querySelector('.appointment-card__practitioner a')?.getAttribute('href')).toBe('/directory/professionals/p-1');
    expect(upcoming.querySelector('.appointment-card__site a')?.getAttribute('href')).toBe('/directory/establishments/e-1');
    expect(sections[1].textContent).toContain('RV-P');
    expect(queries().map((q) => q.scope).sort()).toEqual(['past', 'upcoming']);
  });

  it('Given_APersonFilter_When_Chosen_Then_BothListsAreReadForThatPerson', async () => {
    const { ui } = await open();

    await ui.fill('.mine__person', 'child', 'change');

    expect(queries().slice(-2).map((q) => q.patientId)).toEqual(['child', 'child']);
    await ui.fill('.mine__person', '', 'change');
    expect(queries().slice(-2).every((q) => q.patientId === undefined)).toBe(true);
  });

  it('Given_MoreAppointments_When_ShowMore_Then_TheNextPageIsAppended', async () => {
    const { ui } = await open(
      api0().on(listMyAppointments, (p: Query) => ({
        items: [appointment({ id: `${p.scope}-${p.page}`, code: `RV-${p.scope}-${p.page}` })],
        page: p.page,
        pageSize: 20,
        totalCount: p.scope === 'upcoming' ? 21 : 1,
      })),
    );

    await ui.click('.mine__more');

    expect(ui.el.textContent).toContain('RV-upcoming-1');
    expect(ui.el.textContent).toContain('RV-upcoming-2');
    expect(queries().at(-1)).toEqual(expect.objectContaining({ scope: 'upcoming', page: 2 }));
    await ui.click('.mine__more');
    expect(ui.el.textContent).toContain('RV-upcoming-3');
  });

  it('Given_NoAppointment_When_Opened_Then_AnEmptyStateInvitesToSearch', async () => {
    const { ui } = await open(api0().on(listMyAppointments, () => ({ items: [], page: 1, pageSize: 20, totalCount: 0 })));

    expect(ui.el.textContent).toContain(T.appointments.mine.emptyUpcoming);
    expect(ui.el.textContent).toContain(T.appointments.mine.emptyPast);
    expect(ui.el.querySelector('a.mine__search')?.getAttribute('href')).toBe('/search');
  });

  it('Given_AFailure_When_Retried_Then_TheListsAreShown', async () => {
    let attempts = 0;
    const { ui } = await open(
      api0().on(listMyAppointments, () => {
        attempts += 1;
        if (attempts <= 2) {
          throw problem(503, 'gateway.upstream_unavailable');
        }
        return { items: [appointment()], page: 1, pageSize: 20, totalCount: 1 };
      }),
    );

    expect(ui.text('.mine__error')).toContain(ERR.gateway.upstream_unavailable);
    await ui.click('.mine__retry');

    expect(ui.el.querySelectorAll('app-ui-appointment-card').length).toBeGreaterThan(0);
  });

  it('Given_AWaitlistEntry_When_Opened_Then_ItIsListedAndCanBeRemovedAfterConfirmation', async () => {
    let entries = [{ id: 'w-1', professionalId: 'p-1', patientId: 'child', professionalDisplayName: 'Dr Awa', wantedFrom: '2026-12-28T00:00:00Z', wantedTo: '2027-01-05T00:00:00Z' }];
    const { ui, confirmations, notifications } = await open(
      api0()
        .on(listMyWaitlistEntries, () => entries)
        .on(leaveWaitlist, () => {
          entries = [];
        }),
    );

    expect(ui.text('.waitlist__entry')).toContain('Dr Awa');
    expect(ui.text('.waitlist__entry')).toContain('Aya Koné');
    expect(ui.el.querySelector('.waitlist__entry a.waitlist__practitioner')?.getAttribute('href')).toBe('/directory/professionals/p-1');
    expect(ui.text('.waitlist__window')).toContain('2027');
    await ui.click('.waitlist__leave');
    expect(api.paramsOf(leaveWaitlist)).toEqual([]);
    confirmations[0].accept();
    await ui.settle();

    expect(api.paramsOf(leaveWaitlist)).toEqual([{ entryId: 'w-1' }]);
    expect(ui.text('.waitlist__empty')).toContain(T.appointments.waitlist.empty);
    expect(notifications.summaries('success')).toContain(T.appointments.waitlist.removed);
  });

  it('Given_EntriesWithoutWindowOrRemovalRefused_When_Shown_Then_NoWindowAndATranslatedError', async () => {
    const { ui, confirmations } = await open(
      api0()
        .on(listMyWaitlistEntries, () => [{ id: 'w-1', patientId: 'me', professionalDisplayName: 'Dr Awa' }])
        .on(leaveWaitlist, () => {
          throw problem(404, 'appointment.waitlist_entry_not_found');
        }),
    );

    expect(ui.el.querySelector('.waitlist__window')).toBeNull();
    await ui.click('.waitlist__leave');
    confirmations[0].accept();
    await ui.settle();

    expect(ui.text('.waitlist__error')).toContain(ERR.appointment.waitlist_entry_not_found);
    expect(ui.el.querySelector('.waitlist__entry')).toBeNull();
  });

  it('Given_AFailedRemoval_When_TheOutcomeIsUnknown_Then_TheEntryStays', async () => {
    const { ui, confirmations } = await open(
      api0()
        .on(listMyWaitlistEntries, () => [{ id: 'w-1', patientId: 'me', professionalDisplayName: 'Dr Awa' }])
        .on(leaveWaitlist, () => {
          throw problem(503, 'gateway.upstream_unavailable');
        }),
    );

    await ui.click('.waitlist__leave');
    confirmations[0].accept();
    await ui.settle();

    expect(ui.el.querySelector('.waitlist__entry')).not.toBeNull();
    expect(ui.text('.waitlist__error')).toContain(ERR.gateway.upstream_unavailable);
  });

  it('Given_AFailureOnTheNextPage_When_ShowMore_Then_ATranslatedError', async () => {
    const { ui } = await open(
      api0().on(listMyAppointments, (p: Query) => {
        if (p.page > 1) {
          throw problem(503, 'gateway.upstream_unavailable');
        }
        return { items: [appointment()], page: 1, pageSize: 20, totalCount: 21 };
      }),
    );

    await ui.click('.mine__more');

    expect(ui.text('.mine__error')).toContain(ERR.gateway.upstream_unavailable);
  });

  it('Given_HalfOpenWindows_When_Shown_Then_TheKnownBoundIsWritten', async () => {
    const { ui } = await open(
      api0().on(listMyWaitlistEntries, () => [
        { id: 'w-1', patientId: 'me', professionalDisplayName: 'Dr Awa', wantedFrom: '2026-12-28T00:00:00Z' },
        { id: 'w-2', patientId: 'me', professionalDisplayName: 'Dr Awa', wantedTo: '2027-02-05T00:00:00Z' },
      ]),
    );

    const windows = Array.from(ui.el.querySelectorAll('.waitlist__window')).map((w) => w.textContent);
    expect(windows).toHaveLength(2);
    expect(windows[0]).toContain('28');
    expect(windows[1]).toContain('2027');
  });

  it('Given_TheWaitingListCannotBeRead_When_Opened_Then_ATranslatedError', async () => {
    const { ui } = await open(
      api0().on(listMyWaitlistEntries, () => {
        throw problem(503, 'gateway.upstream_unavailable');
      }),
    );

    expect(ui.text('.waitlist__error')).toContain(ERR.gateway.upstream_unavailable);
  });


  it('Given_AnAppointmentAwaitingPayment_When_Listed_Then_PayIsOffered', async () => {
    const { ui } = await open(
      api0().on(listMyAppointments, (p: Query) => ({
        items: p.scope === 'upcoming' ? [appointment({ status: 'pending_payment', paymentMode: 'online' })] : [],
        page: 1,
        pageSize: 20,
        totalCount: p.scope === 'upcoming' ? 1 : 0,
      })),
    );

    expect(ui.el.querySelector('a.mine__pay')?.getAttribute('href')).toBe('/rendez-vous/r-1/paiement');
  });
});
