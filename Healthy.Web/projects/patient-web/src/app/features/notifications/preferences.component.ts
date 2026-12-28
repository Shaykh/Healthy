import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, getMyNotificationPreferences, NotificationPreferences, updateMyNotificationPreferences } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import { NoticeComponent, PageHeaderComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../core/action-feedback';

/**
 * Préférences de notification (US-045, RG-049) : rappels au choix ; les SMS de confirmation, d'annulation et de déplacement sont
 * montrés cochés et non désactivables. La préférence e-mail est sans effet aujourd'hui (D11) : elle n'est pas affichée et la valeur
 * lue du serveur est renvoyée inchangée à l'enregistrement.
 */
@Component({
  selector: 'hy-preferences',
  imports: [MatButtonModule, TranslocoPipe, NoticeComponent, PageHeaderComponent],
  template: `
    <app-ui-page-header [title]="'preferences.title' | transloco" [intro]="'preferences.intro' | transloco" />

    @if (error(); as message) {
      <app-ui-notice severity="danger" class="preferences__error">{{ message }}</app-ui-notice>
    }
    @if (loading()) {
      <p class="preferences__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
    } @else if (preferences(); as p) {
      <form class="preferences__form" (submit)="save($event, reminders.checked, p.email)" novalidate>
        <fieldset class="panel">
          <legend>{{ 'preferences.optionalTitle' | transloco }}</legend>
          <label class="choice">
            <input #reminders type="checkbox" class="preferences__reminders" [checked]="p.reminders" />
            {{ 'preferences.reminders' | transloco }}
          </label>
        </fieldset>
        <fieldset class="panel preferences__mandatory">
          <legend>{{ 'preferences.mandatoryTitle' | transloco }}</legend>
          <p class="hint">{{ 'preferences.mandatoryHint' | transloco }}</p>
          @for (sms of mandatory; track sms) {
            <label class="choice">
              <input type="checkbox" checked disabled />
              {{ 'preferences.' + sms | transloco }}
            </label>
          }
        </fieldset>
        <div class="actions"><button mat-flat-button type="submit" [disabled]="busy()">{{ 'preferences.save' | transloco }}</button></div>
      </form>
    } @else {
      <div class="actions"><button mat-stroked-button type="button" class="preferences__retry" (click)="load()">{{ 'directory.common.retry' | transloco }}</button></div>
    }
  `,
  styleUrl: '../appointments/appointments.scss',
  styles: `
    .choice {
      display: flex;
      align-items: center;
      gap: var(--hy-space-8);
      min-block-size: var(--hy-density-touch-target);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PreferencesComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);

  protected readonly mandatory = ['confirmation', 'cancellation', 'reschedule'] as const;
  protected readonly preferences = signal<NotificationPreferences | null>(null);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  ngOnInit(): Promise<void> {
    return this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      this.preferences.set(await this.api.invoke(getMyNotificationPreferences));
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.loading.set(false);
    }
  }

  protected async save(event: Event, reminders: boolean, email: boolean): Promise<void> {
    event.preventDefault();
    this.busy.set(true);
    this.error.set(null);
    try {
      this.preferences.set(await this.api.invoke(updateMyNotificationPreferences, { body: { reminders, email } }));
      this.feedback.success('preferences.saved');
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.busy.set(false);
    }
  }
}
