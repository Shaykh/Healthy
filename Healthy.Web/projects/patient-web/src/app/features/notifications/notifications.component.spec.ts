import { listMyNotifications, markNotificationRead, Notification } from '@healthy/shared/api';

import { openScreen, patientApi, Screen } from '../../testing/appointments';
import { FakeApi } from '../../testing/fake-api';
import { problem } from '../../testing/problem';
import { ERR, T } from '../../testing/translations';
import { NotificationsComponent } from './notifications.component';

const ROUTES = [{ path: 'notifications', component: NotificationsComponent }];
const ITEMS: Notification[] = [
  { id: 'n-1', title: 'Rendez-vous confirmé', body: 'RV-1 le 30/12 a 09:30', kind: 'appointment_confirmed', appointmentId: 'r-1', occurredAt: '2026-12-24T10:00:00Z' },
  { id: 'n-2', title: 'Créneau libéré', body: 'Un creneau', kind: 'waitlist_offer', waitlistOfferId: 'o-1', occurredAt: '2026-12-23T10:00:00Z', readAt: '2026-12-23T11:00:00Z' },
  { id: 'n-3', title: 'Info', body: 'Sans lien' },
];

describe('NotificationsComponent (US-046)', () => {
  let api: FakeApi;

  const api0 = (): FakeApi =>
    patientApi()
      .on(listMyNotifications, (p: { page: number }) => ({ items: p.page === 1 ? ITEMS : [], page: p.page, pageSize: 20, totalCount: 21 }))
      .on(markNotificationRead, () => undefined);

  const open = async (fake: FakeApi = api0()): Promise<Screen> => {
    api = fake;
    return openScreen(api, ROUTES, '/notifications');
  };

  it('Given_Notifications_When_Opened_Then_UnreadAreNamedAndLinkToTheAppointmentOrTheOffer', async () => {
    const { ui } = await open();

    const items = Array.from(ui.el.querySelectorAll('.notifications__item'));
    expect(items).toHaveLength(3);
    expect(items[0].textContent).toContain(T.notifications.unread);
    expect(items[1].textContent).not.toContain(T.notifications.unread);
    expect(items[0].querySelector('a')?.getAttribute('href')).toBe('/rendez-vous/r-1');
    expect(items[1].querySelector('a')?.getAttribute('href')).toBe('/rendez-vous/offre/o-1');
    expect(items[2].querySelector('a')).toBeNull();
    expect(items[1].querySelector('.notifications__read')).toBeNull();
    expect(items[0].textContent).toContain('09:30');
  });

  it('Given_AnUnreadOne_When_MarkedAsRead_Then_ItIsNoLongerUnread', async () => {
    const { ui } = await open();

    await ui.click('.notifications__read');

    expect(api.paramsOf(markNotificationRead)).toEqual([{ notificationId: 'n-1' }]);
    expect(ui.el.querySelectorAll('.notifications__item')[0].textContent).not.toContain(T.notifications.unread);
  });

  it('Given_APagedList_When_Navigating_Then_TheOtherPageIsRead', async () => {
    const { ui } = await open();
    expect((ui.el.querySelector('.notifications__previous') as HTMLButtonElement).disabled).toBe(true);

    await ui.click('.notifications__next');

    expect(ui.text('.notifications__empty')).toContain(T.notifications.empty);
    expect((api.paramsOf(listMyNotifications)[1] as { page: number }).page).toBe(2);
    await ui.click('.notifications__previous');
    expect(ui.el.querySelectorAll('.notifications__item')).toHaveLength(3);
  });

  it('Given_Failures_When_ListingOrMarking_Then_TranslatedErrors', async () => {
    let fail = true;
    const { ui } = await open(
      api0()
        .on(listMyNotifications, () => {
          if (fail) {
            fail = false;
            throw problem(503, 'gateway.upstream_unavailable');
          }
          return { items: ITEMS.slice(0, 1), page: 1, pageSize: 20, totalCount: 1 };
        })
        .on(markNotificationRead, () => {
          throw problem(404, 'notification.not_found');
        }),
    );

    expect(ui.text('.notifications__error')).toContain(ERR.gateway.upstream_unavailable);
    await ui.click('.notifications__retry');
    await ui.click('.notifications__read');

    expect(ui.text('.notifications__error')).toContain(ERR.notification.not_found);
  });

  it.each(['payment_failed', 'payment_refunded'] as const)('Given_APaymentNotification_When_Listed_Then_ItLinksToThePayment (%s)', async (kind) => {
    const items: Notification[] = [{ id: 'n-9', title: 'Paiement', body: 'x', kind, appointmentId: 'r-9' }];
    const { ui } = await open(api0().on(listMyNotifications, () => ({ items, page: 1, pageSize: 20, totalCount: 1 })));

    expect(ui.el.querySelector('.notifications__item a')?.getAttribute('href')).toBe('/rendez-vous/r-9/paiement');
  });
});
