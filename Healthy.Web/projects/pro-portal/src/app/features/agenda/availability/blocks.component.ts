import { ChangeDetectionStrategy, Component, effect, inject, input, signal, untracked } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, Block, blockSlots, ConflictingAppointment, getAgenda, unblockSlots } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  abidjanDayKey,
  abidjanDayLabel,
  abidjanTime,
  addDays,
  ConfirmService,
  dayStartIso,
  EmptyStateComponent,
  FORM_FIELD_DEFAULTS,
  NoticeComponent,
  SectionCardComponent,
} from '@healthy/shared/ui';

import { ActionFeedback } from '../../../core/action-feedback';
import { problemExtension } from '../../../core/problem-extension';

/** Fenêtre lue pour lister les blocages : 42 jours à partir d'aujourd'hui, borne du contrat `getAgenda`. */
const WINDOW_DAYS = 42;

/**
 * Blocages d'un praticien (US-040, RG-045, D9) : listés depuis l'agenda des 42 prochains jours, ajout et levée. Un blocage qui
 * recoupe des rendez-vous est refusé (`409` `appointment.block_has_appointments`) et la liste des rendez-vous à traiter s'affiche ;
 * un blocage qui en recoupe un autre aussi (`appointment.block_overlap`). Heures saisies et affichées en heure d'Abidjan (UTC+0).
 */
@Component({
  selector: 'hy-blocks',
  imports: [RouterLink, ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, TranslocoPipe, EmptyStateComponent, NoticeComponent, SectionCardComponent],
  providers: [FORM_FIELD_DEFAULTS],
  template: `
    <app-ui-section-card [title]="'agenda.blocks.title' | transloco" [intro]="'agenda.blocks.intro' | transloco">
      @if (error(); as message) {
        <app-ui-notice severity="danger" class="blocks__error">
          {{ message }}
          @if (appointments().length > 0) {
            <p class="blocks__appointments-title">{{ 'agenda.blocks.appointmentsToHandle' | transloco }}</p>
            <ul class="blocks__appointments">
              @for (appointment of appointments(); track appointment.id) {
                <li class="blocks__appointment">
                  <a routerLink="/agenda" [queryParams]="{ date: dayOf(appointment), appointment: appointment.id }">{{ appointmentText(appointment) }}</a>
                </li>
              }
            </ul>
          }
        </app-ui-notice>
      }
      @if (blocks().length === 0) {
        <app-ui-empty-state class="blocks__empty" icon="event_busy" [message]="'agenda.blocks.empty' | transloco" />
      } @else {
        <ul class="blocks__list">
          @for (block of blocks(); track block.id) {
            <li class="blocks__row">
              <span class="blocks__period">{{ periodText(block) }}</span>
              @if (block.reason) {
                <span class="blocks__reason">{{ block.reason }}</span>
              }
              @if (canManage()) {
                <button mat-stroked-button type="button" class="blocks__lift" [disabled]="busy()" (click)="lift(block)">{{ 'agenda.blocks.lift' | transloco }}</button>
              }
            </li>
          }
        </ul>
      }

      @if (canManage()) {
        @if (!formOpen()) {
          <button mat-flat-button type="button" class="blocks__open-form" (click)="openForm()">{{ 'agenda.blocks.add' | transloco }}</button>
        } @else {
          <form class="blocks__form" [formGroup]="form" (ngSubmit)="submit()" novalidate>
            <mat-form-field>
              <mat-label>{{ 'agenda.blocks.fields.fromDate' | transloco }}</mat-label>
              <input matInput type="date" formControlName="fromDate" />
            </mat-form-field>
            <mat-form-field>
              <mat-label>{{ 'agenda.blocks.fields.fromTime' | transloco }}</mat-label>
              <input matInput type="time" formControlName="fromTime" />
            </mat-form-field>
            <mat-form-field>
              <mat-label>{{ 'agenda.blocks.fields.toDate' | transloco }}</mat-label>
              <input matInput type="date" formControlName="toDate" />
            </mat-form-field>
            <mat-form-field>
              <mat-label>{{ 'agenda.blocks.fields.toTime' | transloco }}</mat-label>
              <input matInput type="time" formControlName="toTime" />
            </mat-form-field>
            <mat-form-field class="blocks__wide">
              <mat-label>{{ 'agenda.blocks.fields.reason' | transloco }}</mat-label>
              <input matInput formControlName="reason" maxlength="200" />
            </mat-form-field>
            @if (formError(); as message) {
              <app-ui-notice severity="danger" class="blocks__form-error blocks__wide">{{ message }}</app-ui-notice>
            }
            <div class="blocks__form-actions blocks__wide">
              <button mat-flat-button type="submit" [disabled]="busy()">{{ 'agenda.blocks.save' | transloco }}</button>
              <button mat-button type="button" class="blocks__cancel" (click)="closeForm()">{{ 'agenda.blocks.cancel' | transloco }}</button>
            </div>
          </form>
        }
      }
    </app-ui-section-card>
  `,
  styles: `
    .blocks__list {
      display: grid;
      gap: var(--hy-space-8);
      margin: 0 0 var(--hy-space-16);
      padding: 0;
      list-style: none;
    }

    /* Un blocage est toujours en pointillés, comme dans l'agenda. */
    .blocks__row {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-12);
      padding: var(--hy-space-12) var(--hy-space-16);
      border: 2px dashed var(--hy-color-border-control);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-sunken);
    }

    .blocks__period {
      font-weight: var(--hy-font-weight-bold);
      font-variant-numeric: tabular-nums;
    }

    .blocks__reason {
      color: var(--hy-color-text-secondary);
    }

    .blocks__lift {
      margin-inline-start: auto;
    }

    .blocks__form {
      display: grid;
      gap: var(--hy-space-16);
      grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr));
      align-items: start;
      margin-block-start: var(--hy-space-16);
    }

    .blocks__wide {
      grid-column: 1 / -1;
    }

    .blocks__form-actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-8);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlocksComponent {
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly active = inject(ActiveEstablishmentService);
  private readonly confirm = inject(ConfirmService);

  readonly professionalId = input.required<string>();
  readonly canManage = input(false);

  protected readonly blocks = signal<Block[]>([]);
  protected readonly appointments = signal<ConflictingAppointment[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly formError = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly formOpen = signal(false);

  protected readonly form = this.fb.nonNullable.group({
    fromDate: [''],
    fromTime: ['08:00'],
    toDate: [''],
    toTime: ['18:00'],
    reason: [''],
  });

  constructor() {
    effect(() => {
      const professionalId = this.professionalId();
      const establishmentId = this.active.establishmentId();
      untracked(() => {
        this.closeForm();
        void this.reload(professionalId, establishmentId);
      });
    });
  }

  protected openForm(): void {
    const today = abidjanDayKey(new Date().toISOString());
    this.form.reset({ fromDate: today, fromTime: '08:00', toDate: today, toTime: '18:00', reason: '' });
    this.formError.set(null);
    this.formOpen.set(true);
  }

  protected closeForm(): void {
    this.formOpen.set(false);
    this.formError.set(null);
  }

  protected async submit(): Promise<void> {
    const raw = this.form.getRawValue();
    // Africa/Abidjan est à UTC+0 sans changement d'heure : l'heure saisie est l'heure UTC.
    const from = raw.fromDate && raw.fromTime ? new Date(`${raw.fromDate}T${raw.fromTime}:00Z`) : null;
    const to = raw.toDate && raw.toTime ? new Date(`${raw.toDate}T${raw.toTime}:00Z`) : null;
    if (!from || !to || Number.isNaN(from.getTime()) || Number.isNaN(to.getTime()) || to <= from) {
      this.formError.set(this.transloco.translate('agenda.blocks.errors.order'));
      return;
    }
    this.formError.set(null);
    const establishmentId = this.active.establishmentId();
    if (!establishmentId) {
      return;
    }
    const reason = raw.reason.trim();
    const done = await this.run(() =>
      this.api.invoke(blockSlots, {
        'X-Establishment-Id': establishmentId,
        'Idempotency-Key': crypto.randomUUID(),
        body: { professionalId: this.professionalId(), from: from.toISOString(), to: to.toISOString(), ...(reason ? { reason } : {}) },
      }),
    );
    if (done) {
      this.feedback.success('agenda.blocks.created');
      this.closeForm();
      await this.reload(this.professionalId(), establishmentId);
    }
  }

  protected lift(block: Block): void {
    this.confirm.confirm({
      header: this.transloco.translate('agenda.blocks.liftHeader'),
      message: this.transloco.translate('agenda.blocks.liftMessage'),
      icon: 'warning',
      danger: true,
      accept: () => void this.doLift(block),
    });
  }

  protected periodText(block: Block): string {
    const lang = this.transloco.getActiveLang();
    return `${abidjanDayLabel(abidjanDayKey(block.from), lang)} ${abidjanTime(block.from, lang)} → ${abidjanDayLabel(abidjanDayKey(block.to), lang)} ${abidjanTime(block.to, lang)}`;
  }

  protected dayOf(appointment: ConflictingAppointment): string {
    return abidjanDayKey(appointment.start);
  }

  protected appointmentText(appointment: ConflictingAppointment): string {
    const lang = this.transloco.getActiveLang();
    return `${abidjanDayLabel(abidjanDayKey(appointment.start), lang)} ${abidjanTime(appointment.start, lang)}`;
  }

  private async doLift(block: Block): Promise<void> {
    const establishmentId = this.active.establishmentId();
    if (!establishmentId) {
      return;
    }
    const done = await this.run(() => this.api.invoke(unblockSlots, { blockId: block.id, 'X-Establishment-Id': establishmentId }));
    if (done) {
      this.feedback.success('agenda.blocks.lifted');
      await this.reload(this.professionalId(), establishmentId);
    }
  }

  private async reload(professionalId: string, establishmentId: string | null): Promise<void> {
    if (!establishmentId || !professionalId) {
      this.blocks.set([]);
      return;
    }
    const from = abidjanDayKey(new Date().toISOString());
    await this.run(async () => {
      const agenda = await this.api.invoke(getAgenda, {
        'X-Establishment-Id': establishmentId,
        professionalIds: [professionalId],
        from: dayStartIso(from),
        to: dayStartIso(addDays(from, WINDOW_DAYS)),
      });
      this.blocks.set([...agenda.blocks].sort((a, b) => a.from.localeCompare(b.from)));
    });
  }

  private async run(action: () => Promise<unknown>): Promise<boolean> {
    this.busy.set(true);
    this.error.set(null);
    this.appointments.set([]);
    try {
      await action();
      return true;
    } catch (err) {
      const message = httpErrorDetail(err, this.transloco);
      this.error.set(message);
      this.feedback.error(message);
      this.appointments.set(problemExtension<ConflictingAppointment>(err, 'appointments'));
      return false;
    } finally {
      this.busy.set(false);
    }
  }
}
