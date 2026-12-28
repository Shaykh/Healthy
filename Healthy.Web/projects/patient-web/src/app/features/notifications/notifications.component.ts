import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, listMyNotifications, markNotificationRead, Notification } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import { abidjanDateLong, abidjanTime, NoticeComponent, PageHeaderComponent } from '@healthy/shared/ui';

const PAGE_SIZE = 20;

/** Notifications de l'application (US-046) : de la plus récente à la plus ancienne, lecture et lien vers le rendez-vous ou l'offre. */
@Component({
  selector: 'hy-notifications',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, NoticeComponent, PageHeaderComponent],
  template: `
    <app-ui-page-header [title]="'notifications.title' | transloco" [intro]="'notifications.intro' | transloco" />

    @if (error(); as message) {
      <app-ui-notice severity="danger" class="notifications__error">{{ message }}</app-ui-notice>
      <div class="actions"><button mat-stroked-button type="button" class="notifications__retry" (click)="load()">{{ 'directory.common.retry' | transloco }}</button></div>
    }
    @if (loading()) {
      <p class="notifications__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
    } @else {
      @if (items(); as list) {
        <ul class="notifications">
          @for (item of list; track item.id) {
            <li class="panel notifications__item" [class.notifications__item--unread]="!item.readAt">
              <p>
                @if (!item.readAt) {
                  <span class="notifications__unread">{{ 'notifications.unread' | transloco }}</span>
                }
                <strong>{{ item.title }}</strong>
              </p>
              <p>{{ item.body }}</p>
              @if (item.occurredAt) {
                <p class="hint">{{ dateTime(item.occurredAt) }}</p>
              }
              <div class="actions">
                @if (item.waitlistOfferId) {
                  <a mat-stroked-button [routerLink]="['/rendez-vous/offre', item.waitlistOfferId]">{{ 'notifications.openOffer' | transloco }}</a>
                } @else if (item.appointmentId && (item.kind === 'payment_failed' || item.kind === 'payment_refunded')) {
                  <a mat-stroked-button [routerLink]="['/rendez-vous', item.appointmentId, 'paiement']">{{ 'notifications.openPayment' | transloco }}</a>
                } @else if (item.appointmentId) {
                  <a mat-stroked-button [routerLink]="['/rendez-vous', item.appointmentId]">{{ 'notifications.openAppointment' | transloco }}</a>
                }
                @if (!item.readAt) {
                  <button mat-button type="button" class="notifications__read" (click)="markRead(item)">{{ 'notifications.markRead' | transloco }}</button>
                }
              </div>
            </li>
          } @empty {
            <li class="hint notifications__empty">{{ 'notifications.empty' | transloco }}</li>
          }
        </ul>
        <div class="actions">
          <button mat-button type="button" class="notifications__previous" [disabled]="page() === 1" (click)="go(-1)">{{ 'notifications.previous' | transloco }}</button>
          <button mat-button type="button" class="notifications__next" [disabled]="page() * pageSize >= total()" (click)="go(1)">{{ 'notifications.next' | transloco }}</button>
        </div>
      }
    }
  `,
  styleUrl: '../appointments/appointments.scss',
  styles: `
    .notifications {
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .notifications__item--unread {
      border-inline-start: 4px solid var(--hy-color-primary-default);
    }

    .notifications__unread {
      margin-inline-end: var(--hy-space-8);
      color: var(--hy-color-primary-default);
      font-weight: var(--hy-font-weight-bold);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationsComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);

  protected readonly pageSize = PAGE_SIZE;
  protected readonly items = signal<Notification[] | null>(null);
  protected readonly page = signal(1);
  protected readonly total = signal(0);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  ngOnInit(): Promise<void> {
    return this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const result = await this.api.invoke(listMyNotifications, { page: this.page(), pageSize: PAGE_SIZE });
      this.items.set(result.items);
      this.total.set(result.totalCount);
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.loading.set(false);
    }
  }

  protected async go(step: 1 | -1): Promise<void> {
    this.page.update((page) => page + step);
    await this.load();
  }

  protected async markRead(item: Notification): Promise<void> {
    this.error.set(null);
    try {
      await this.api.invoke(markNotificationRead, { notificationId: item.id as string });
      const readAt = new Date().toISOString();
      this.items.update((items) => (items as Notification[]).map((n) => (n.id === item.id ? { ...n, readAt } : n)));
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    }
  }

  protected dateTime(iso: string): string {
    const lang = this.transloco.getActiveLang();
    return `${abidjanDateLong(iso, lang)}, ${abidjanTime(iso, lang)}`;
  }
}
