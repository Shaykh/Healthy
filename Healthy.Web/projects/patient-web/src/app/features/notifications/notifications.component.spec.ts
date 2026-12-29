import { TestBed } from '@angular/core/testing';

import { listMyNotifications, markNotificationRead, Notification } from '@healthy/shared/api';

import { NotificationWatch } from '../../core/notification-watch';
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
      .on(listMyNotifications, (p: { page: number }) => ({ items: p.page === 1 ? ITEMS : [], page: p.page, pageSize: 20, totalCount: 21, unreadCount: 2 }))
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
    expect(items.map((i) => i.classList.contains('notifications__item--read'))).toEqual([false, true, false]);
  });

  it('Given_AnUnreadOne_When_MarkedAsRead_Then_ItIsNoLongerUnread', async () => {
    const { ui } = await open();

    expect(TestBed.inject(NotificationWatch).unread()).toBe(2);

    await ui.click('.notifications__read');

    expect(TestBed.inject(NotificationWatch).unread()).toBe(1);
    expect(ui.el.querySelectorAll('.notifications__item--read')).toHaveLength(2);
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

  it('Given_TheFirstPage_When_ANewOneIsAnnounced_Then_TheListIsReadAgainAndAFailureKeepsIt', async () => {
    const { ui } = await open();
    const watch = TestBed.inject(NotificationWatch);
    api.on(listMyNotifications, () => ({ items: [{ id: 'n-0', title: 'New', body: 'x' }, ...ITEMS], page: 1, pageSize: 20, totalCount: 22, unreadCount: 3 }));

    watch.arrivals.update((n) => n + 1);
    await ui.settle();
    expect(ui.el.querySelectorAll('.notifications__item')).toHaveLength(4);

    api.on(listMyNotifications, () => {
      throw problem(503, 'gateway.upstream_unavailable');
    });
    watch.arrivals.update((n) => n + 1);
    await ui.settle();
    expect(ui.el.querySelectorAll('.notifications__item')).toHaveLength(4);
    expect(ui.el.querySelector('.notifications__error')).toBeNull();
  });

  it('Given_AnotherPage_When_ANewOneIsAnnounced_Then_TheListStays', async () => {
    const { ui } = await open();
    await ui.click('.notifications__next');

    TestBed.inject(NotificationWatch).arrivals.update((n) => n + 1);
    await ui.settle();

    expect(api.paramsOf(listMyNotifications)).toHaveLength(2);
  });

  it('Given_AReadInProgress_When_ThePageChanges_Then_TheLateAnswerIsNotShown', async () => {
    let release: (() => void) | undefined;
    const { ui } = await open();
    api.on(listMyNotifications, (p: { page: number }) =>
      p.page === 1
        ? new Promise((resolve) => (release = () => resolve({ items: ITEMS, page: 1, pageSize: 20, totalCount: 21, unreadCount: 2 })))
        : { items: [], page: 2, pageSize: 20, totalCount: 21, unreadCount: 2 },
    );
    TestBed.inject(NotificationWatch).arrivals.update((n) => n + 1);
    await ui.settle();
    await ui.click('.notifications__next');

    release?.();
    await ui.settle();

    expect(ui.el.querySelectorAll('.notifications__item')).toHaveLength(0);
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
          return { items: ITEMS.slice(0, 1), page: 1, pageSize: 20, totalCount: 1, unreadCount: 1 };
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
    const { ui } = await open(api0().on(listMyNotifications, () => ({ items, page: 1, pageSize: 20, totalCount: 1, unreadCount: 1 })));

    expect(ui.el.querySelector('.notifications__item a')?.getAttribute('href')).toBe('/rendez-vous/r-9/paiement');
  });
});
