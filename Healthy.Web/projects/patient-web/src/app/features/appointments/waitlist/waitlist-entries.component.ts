import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, leaveWaitlist, listMyWaitlistEntries, WaitlistEntry } from '@healthy/shared/api';
import { httpErrorDetail, problemCode } from '@healthy/shared/http';
import { abidjanDateLong, addDays, abidjanDayKey, ConfirmService, NoticeComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../../core/action-feedback';
import { BookingPeople } from '../../../core/booking-people';

/** Mes inscriptions à la liste d'attente et celles de mes proches (US-037), avec retrait confirmé. */
@Component({
  selector: 'hy-waitlist-entries',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, NoticeComponent],
  template: `
    <section class="waitlist" [attr.aria-label]="'appointments.waitlist.mine' | transloco">
      <h2>{{ 'appointments.waitlist.mine' | transloco }}</h2>
      @if (error(); as message) {
        <app-ui-notice severity="danger" class="waitlist__error">{{ message }}</app-ui-notice>
      }
      @if (entries(); as list) {
        @for (entry of list; track entry.id) {
          <div class="panel waitlist__entry">
            <p><strong><a class="waitlist__practitioner" [routerLink]="['/directory/professionals', entry.professionalId]">{{ entry.professionalDisplayName }}</a></strong> · {{ people.label(entry.patientId) }}</p>
            @if (windowText(entry); as text) {
              <p class="hint waitlist__window">{{ text }}</p>
            }
            <button mat-stroked-button type="button" class="waitlist__leave" (click)="leave(entry)">{{ 'appointments.waitlist.leave' | transloco }}</button>
          </div>
        } @empty {
          <p class="hint waitlist__empty">{{ 'appointments.waitlist.empty' | transloco }}</p>
        }
      }
    </section>
  `,
  styleUrl: '../appointments.scss',
  styles: `
    .waitlist__practitioner {
      color: var(--hy-color-text-link);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WaitlistEntriesComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly confirm = inject(ConfirmService);
  private readonly feedback = inject(ActionFeedback);
  protected readonly people = inject(BookingPeople);

  protected readonly entries = signal<WaitlistEntry[] | null>(null);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected windowText(entry: WaitlistEntry): string {
    const lang = this.transloco.getActiveLang();
    const from = entry.wantedFrom ? abidjanDateLong(entry.wantedFrom, lang) : '';
    // `wantedTo` est le début du jour qui suit le dernier jour souhaité.
    const to = entry.wantedTo ? abidjanDateLong(`${addDays(abidjanDayKey(entry.wantedTo), -1)}T00:00:00Z`, lang) : '';
    const key = from && to ? 'window' : from ? 'windowFrom' : to ? 'windowTo' : '';
    return key ? this.transloco.translate(`appointments.waitlist.${key}`, { from, to }) : '';
  }

  protected leave(entry: WaitlistEntry): void {
    this.confirm.confirm({
      header: this.transloco.translate('appointments.waitlist.leaveHeader'),
      message: this.transloco.translate('appointments.waitlist.leaveMessage'),
      icon: 'warning',
      danger: true,
      accept: () => void this.doLeave(entry),
    });
  }

  private async doLeave(entry: WaitlistEntry): Promise<void> {
    this.error.set(null);
    try {
      await this.api.invoke(leaveWaitlist, { entryId: entry.id as string });
      this.feedback.success('appointments.waitlist.removed');
      await this.load();
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
      // Déjà retirée ou honorée : elle n'existe plus, elle quitte l'écran.
      if (problemCode(err) === 'appointment.waitlist_entry_not_found') {
        this.entries.set((this.entries() as WaitlistEntry[]).filter((item) => item.id !== entry.id));
      }
    }
  }

  private async load(): Promise<void> {
    try {
      this.entries.set(await this.api.invoke(listMyWaitlistEntries, {}));
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    }
  }
}
