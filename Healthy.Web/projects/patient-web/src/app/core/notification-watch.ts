import { inject, Injectable, signal } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';

import { Api, listMyNotifications, PagedNotifications } from '@healthy/shared/api';
import { NotificationService } from '@healthy/shared/ui';

import { TICKER } from './ticker';

/** Délai entre deux relectures. */
export const WATCH_INTERVAL_MS = 30_000;
/** Durée d'affichage de l'annonce, plus longue que le défaut : elle n'est pas attendue. */
const TOAST_LIFE_MS = 6_000;
/** Notifications relues à chaque fois : seules les plus récentes servent à repérer les nouvelles. */
const WATCH_PAGE_SIZE = 10;

/**
 * Suivi des notifications d'un patient connecté (US-046, ANO-17-006) : nombre de non lues affiché dans l'en-tête et annonce des
 * nouvelles. Relit la première page toutes les 30 secondes, seulement quand l'onglet est visible, et dès son retour à l'écran.
 * Un échec reste silencieux : la relecture suivante corrige.
 */
@Injectable({ providedIn: 'root' })
export class NotificationWatch {
  private readonly api = inject(Api);
  private readonly ticker = inject(TICKER);
  private readonly toasts = inject(NotificationService);
  private readonly transloco = inject(TranslocoService);
  /** Notifications déjà vues ; `null` avant la première lecture, qui n'annonce rien. */
  private known: Set<string> | null = null;
  private started = false;

  /** Notifications non lues, toutes pages confondues. */
  readonly unread = signal(0);
  /** Augmente à chaque annonce : l'écran Notifications relit alors sa liste. */
  readonly arrivals = signal(0);

  /** Commence le suivi, une seule fois par ouverture du site. */
  start(): void {
    if (this.started) {
      return;
    }
    this.started = true;
    document.addEventListener('visibilitychange', () => void this.refresh());
    this.tick();
  }

  /** Retient une page lue par l'écran Notifications : ce qui y est affiché n'est pas annoncé ensuite. */
  seen(page: PagedNotifications): void {
    this.unread.set(page.unreadCount);
    this.remember(page);
  }

  /** Une notification vient d'être marquée comme lue. */
  markedRead(): void {
    this.unread.update((count) => Math.max(0, count - 1));
  }

  private tick(): void {
    void this.refresh();
    this.ticker.later(WATCH_INTERVAL_MS, () => this.tick());
  }

  private async refresh(): Promise<void> {
    if (document.hidden) {
      return;
    }
    let page: PagedNotifications;
    try {
      page = await this.api.invoke(listMyNotifications, { page: 1, pageSize: WATCH_PAGE_SIZE });
    } catch {
      return;
    }
    const known = this.known;
    const fresh = known ? page.items.filter((item) => !item.readAt && !known.has(item.id as string)) : [];
    this.seen(page);
    if (fresh.length > 0) {
      this.arrivals.update((count) => count + 1);
      const summary =
        fresh.length === 1
          ? this.transloco.translate('notifications.arrivedOne', { title: fresh[0].title })
          : this.transloco.translate('notifications.arrivedMany', { count: fresh.length });
      this.toasts.add({ severity: 'info', summary, life: TOAST_LIFE_MS });
    }
  }

  private remember(page: PagedNotifications): void {
    this.known ??= new Set();
    for (const item of page.items) {
      this.known.add(item.id as string);
    }
  }
}
