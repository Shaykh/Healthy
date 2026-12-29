import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { listMyNotifications, Notification } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../testing/notifications';
import { problem } from '../testing/problem';
import { FakeTicker, provideFakeTicker } from '../testing/ticker';
import { EN } from '../testing/translations';
import { NotificationWatch, WATCH_INTERVAL_MS } from './notification-watch';

const item = (id: string, over: Partial<Notification> = {}): Notification => ({ id, title: `Title ${id}`, body: 'x', ...over });
const settle = (): Promise<void> => new Promise((resolve) => setTimeout(resolve));

describe('NotificationWatch (US-046, ANO-17-006)', () => {
  let api: FakeApi;
  let ticker: FakeTicker;
  let toasts: FakeNotifications;
  let watch: NotificationWatch;
  let items: Notification[];
  let unread: number;
  let hidden: boolean;

  const reads = (): number => api.paramsOf(listMyNotifications).length;
  const nextRead = (): Promise<void> => ticker.advance(WATCH_INTERVAL_MS, settle);

  beforeEach(async () => {
    items = [item('n-1')];
    unread = 1;
    hidden = false;
    vi.spyOn(document, 'hidden', 'get').mockImplementation(() => hidden);
    api = new FakeApi().on(listMyNotifications, () => ({ items, page: 1, pageSize: 10, totalCount: items.length, unreadCount: unread }));
    ticker = new FakeTicker();
    toasts = new FakeNotifications();
    TestBed.configureTestingModule({
      providers: [provideTestTransloco({ en: EN }), provideFakeApi(api), provideFakeTicker(ticker), provideFakeNotifications(toasts)],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    watch = TestBed.inject(NotificationWatch);
  });

  afterEach(() => vi.restoreAllMocks());

  it('Given_UnreadOnes_When_Started_Then_TheyAreCountedWithoutAnnouncement', async () => {
    watch.start();
    watch.start();
    await settle();

    expect(watch.unread()).toBe(1);
    expect(reads()).toBe(1);
    expect(toasts.shown).toEqual([]);
  });

  it('Given_ANewOne_When_ReadAgain_Then_ItIsAnnouncedOnceByItsTitle', async () => {
    watch.start();
    await settle();
    items = [item('n-2'), ...items];
    unread = 2;

    await nextRead();
    await nextRead();

    expect(watch.unread()).toBe(2);
    expect(watch.arrivals()).toBe(1);
    expect(toasts.shown).toHaveLength(1);
    expect(toasts.shown[0]).toMatchObject({ severity: 'info', summary: 'New notification: Title n-2' });
  });

  it('Given_SeveralNewOnes_When_ReadAgain_Then_OneAnnouncementGivesTheirNumber', async () => {
    watch.start();
    await settle();
    items = [item('n-4', { readAt: '2026-12-29T10:00:00Z' }), item('n-3'), item('n-2'), ...items];

    await nextRead();

    expect(toasts.shown.map((m) => m.summary)).toEqual(['2 new notifications']);
  });

  it('Given_APageAlreadyShown_When_ReadAgain_Then_NothingIsAnnounced', async () => {
    watch.start();
    await settle();
    items = [item('n-2'), ...items];
    unread = 2;
    watch.seen({ items, page: 1, pageSize: 20, totalCount: 2, unreadCount: 2 });

    await nextRead();

    expect(watch.unread()).toBe(2);
    expect(toasts.shown).toEqual([]);
  });

  it('Given_AHiddenTab_When_TimePasses_Then_NothingIsReadUntilItIsShownAgain', async () => {
    watch.start();
    await settle();
    hidden = true;
    await nextRead();
    expect(reads()).toBe(1);

    hidden = false;
    document.dispatchEvent(new Event('visibilitychange'));
    await settle();

    expect(reads()).toBe(2);
  });

  it('Given_AFailure_When_Reading_Then_TheCountStaysAndTheNextReadCatchesUp', async () => {
    watch.start();
    await settle();
    api.on(listMyNotifications, () => {
      throw problem(503, 'gateway.upstream_unavailable');
    });
    await nextRead();
    expect(watch.unread()).toBe(1);
    expect(toasts.shown).toEqual([]);

    api.on(listMyNotifications, () => ({ items: [], page: 1, pageSize: 10, totalCount: 1, unreadCount: 0 }));
    await nextRead();

    expect(watch.unread()).toBe(0);
  });

  it('Given_OneUnread_When_MarkedRead_Then_TheCountGoesDownButNeverBelowZero', async () => {
    watch.start();
    await settle();

    watch.markedRead();
    watch.markedRead();

    expect(watch.unread()).toBe(0);
  });
});
