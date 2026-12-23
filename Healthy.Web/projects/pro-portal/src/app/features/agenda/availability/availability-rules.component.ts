import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import {
  Api,
  AvailabilityConflict,
  AvailabilityRule,
  AvailabilityRuleInput,
  createAvailabilityRule,
  deleteAvailabilityRule,
  listAvailabilityRules,
  updateAvailabilityRule,
} from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import { ConfirmService, EmptyStateComponent, FORM_FIELD_DEFAULTS, NoticeComponent, SectionCardComponent, StatusBadgeComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../../core/action-feedback';
import { problemExtension } from '../../../core/problem-extension';
import { AgendaReferences } from '../agenda-references';

/** Jours de la semaine du contrat : 1 = lundi à 7 = dimanche. */
export const WEEKDAYS = [1, 2, 3, 4, 5, 6, 7] as const;

/**
 * Plages de disponibilité récurrentes d'un praticien (US-039, D9) : liste, création, modification et suppression ; chevauchement
 * refusé (`409` `appointment.availability_overlap`) avec les plages en conflit (`conflicts`, sans identité d'un autre établissement,
 * RG-033). Sans le droit de gestion (`canManage` faux : accueil, remplaçant), l'écran est en lecture seule.
 */
@Component({
  selector: 'hy-availability-rules',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    TranslocoPipe,
    EmptyStateComponent,
    NoticeComponent,
    SectionCardComponent,
    StatusBadgeComponent,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  template: `
    <app-ui-section-card [title]="'agenda.rules.title' | transloco" [intro]="'agenda.rules.intro' | transloco">
      @if (!references.available()) {
        <app-ui-notice severity="warning" class="rules__references-notice">{{ 'agenda.referencesUnavailable' | transloco }}</app-ui-notice>
      }
      @if (error(); as message) {
        <app-ui-notice severity="danger" class="rules__error">
          {{ message }}
          @if (conflicts().length > 0) {
            <ul class="rules__conflicts">
              @for (conflict of conflicts(); track $index) {
                <li class="rules__conflict">{{ conflictText(conflict) }}</li>
              }
            </ul>
          }
        </app-ui-notice>
      }
      @if (rules().length === 0) {
        <app-ui-empty-state class="rules__empty" icon="event_available" [message]="'agenda.rules.empty' | transloco" />
      } @else {
        <ul class="rules__list">
          @for (rule of rules(); track rule.id) {
            <li class="rules__row">
              <span class="rules__day">{{ 'agenda.weekdays.' + rule.weekday | transloco }}</span>
              <span class="rules__hours">{{ rule.startTime }}–{{ rule.endTime }}</span>
              <span class="rules__site">{{ references.siteNames()[rule.siteId] ?? '' }}</span>
              <span class="rules__acts">{{ actLabels(rule) }}</span>
              <app-ui-status-badge
                [label]="(rule.onlineBooking ? 'agenda.rules.online' : 'agenda.rules.offline') | transloco"
                [severity]="rule.onlineBooking ? 'success' : 'neutral'"
              />
              @if (rule.validFrom || rule.validTo) {
                <span class="rules__validity">{{ validityText(rule) }}</span>
              }
              @if (canManage()) {
                <span class="rules__actions">
                  <button mat-stroked-button type="button" class="rules__edit" [disabled]="busy()" (click)="edit(rule)">{{ 'agenda.rules.edit' | transloco }}</button>
                  <button mat-stroked-button type="button" class="rules__delete" [disabled]="busy()" (click)="remove(rule)">{{ 'agenda.rules.delete' | transloco }}</button>
                </span>
              }
            </li>
          }
        </ul>
      }

      @if (canManage() && references.available()) {
        @if (!formOpen()) {
          <button mat-flat-button type="button" class="rules__open-form" (click)="openForm()">{{ 'agenda.rules.add' | transloco }}</button>
        } @else {
          <form class="rules__form" [formGroup]="form" (ngSubmit)="submit()" novalidate>
            <h3 class="rules__form-title">{{ (editingId() ? 'agenda.rules.editTitle' : 'agenda.rules.addTitle') | transloco }}</h3>
            <mat-form-field floatLabel="always">
              <mat-label>{{ 'agenda.rules.fields.weekday' | transloco }}</mat-label>
              <select matNativeControl formControlName="weekday">
                @for (day of weekdays; track day) {
                  <option [value]="day">{{ 'agenda.weekdays.' + day | transloco }}</option>
                }
              </select>
            </mat-form-field>
            <mat-form-field>
              <mat-label>{{ 'agenda.rules.fields.startTime' | transloco }}</mat-label>
              <input matInput type="time" formControlName="startTime" />
            </mat-form-field>
            <mat-form-field>
              <mat-label>{{ 'agenda.rules.fields.endTime' | transloco }}</mat-label>
              <input matInput type="time" formControlName="endTime" />
            </mat-form-field>
            <mat-form-field floatLabel="always">
              <mat-label>{{ 'agenda.rules.fields.site' | transloco }}</mat-label>
              <select matNativeControl formControlName="siteId">
                <option value="">{{ 'agenda.rules.fields.sitePlaceholder' | transloco }}</option>
                @for (site of references.sites(); track site.id) {
                  <option [value]="site.id">{{ site.name }}</option>
                }
              </select>
            </mat-form-field>
            <fieldset class="rules__acts-field">
              <legend>{{ 'agenda.rules.fields.acts' | transloco }}</legend>
              @for (act of practitionerActs(); track act.id) {
                <label class="rules__act">
                  <input type="checkbox" [attr.data-act]="act.id" [checked]="selectedActs().has(act.id)" (change)="toggleAct(act.id, $any($event.target).checked)" />
                  {{ act.label }} ({{ act.durationMinutes }} min)
                </label>
              } @empty {
                <p class="rules__no-acts">{{ 'agenda.rules.noActs' | transloco }}</p>
              }
            </fieldset>
            <label class="rules__online"><input type="checkbox" formControlName="onlineBooking" /> {{ 'agenda.rules.fields.onlineBooking' | transloco }}</label>
            <mat-form-field>
              <mat-label>{{ 'agenda.rules.fields.validFrom' | transloco }}</mat-label>
              <input matInput type="date" formControlName="validFrom" />
            </mat-form-field>
            <mat-form-field>
              <mat-label>{{ 'agenda.rules.fields.validTo' | transloco }}</mat-label>
              <input matInput type="date" formControlName="validTo" />
            </mat-form-field>
            @if (formError(); as message) {
              <app-ui-notice severity="danger" class="rules__form-error rules__wide">{{ message }}</app-ui-notice>
            }
            <div class="rules__form-actions rules__wide">
              <button mat-flat-button type="submit" [disabled]="busy()">{{ 'agenda.rules.save' | transloco }}</button>
              <button mat-button type="button" class="rules__cancel" (click)="closeForm()">{{ 'agenda.rules.cancel' | transloco }}</button>
            </div>
          </form>
        }
      }
    </app-ui-section-card>
  `,
  styles: `
    .rules__list {
      display: grid;
      gap: var(--hy-space-8);
      margin: 0 0 var(--hy-space-16);
      padding: 0;
      list-style: none;
    }

    .rules__row {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-12);
      padding: var(--hy-space-12) var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
    }

    .rules__day {
      min-inline-size: 6rem;
      font-weight: var(--hy-font-weight-bold);
    }

    .rules__hours {
      font-variant-numeric: tabular-nums;
    }

    .rules__acts,
    .rules__validity,
    .rules__site {
      color: var(--hy-color-text-secondary);
    }

    .rules__actions {
      display: flex;
      gap: var(--hy-space-8);
      margin-inline-start: auto;
    }

    .rules__conflicts {
      margin: var(--hy-space-8) 0 0;
      padding-inline-start: var(--hy-space-16);
    }

    .rules__form {
      display: grid;
      gap: var(--hy-space-16);
      grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
      align-items: start;
      margin-block-start: var(--hy-space-16);
    }

    .rules__form-title,
    .rules__wide,
    .rules__acts-field {
      grid-column: 1 / -1;
    }

    .rules__acts-field {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
    }

    .rules__form-actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-8);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AvailabilityRulesComponent {
  protected readonly references = inject(AgendaReferences);
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly active = inject(ActiveEstablishmentService);
  private readonly confirm = inject(ConfirmService);

  /** Praticien dont les plages sont affichées. */
  readonly professionalId = input.required<string>();
  /** Droit de gestion (POL-154) : sans lui, lecture seule. */
  readonly canManage = input(false);

  protected readonly weekdays = WEEKDAYS;
  protected readonly rules = signal<AvailabilityRule[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly conflicts = signal<AvailabilityConflict[]>([]);
  protected readonly formError = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly selectedActs = signal<ReadonlySet<string>>(new Set());

  protected readonly practitionerActs = computed(() => this.references.acts().filter((a) => a.professionalId === this.professionalId()));

  protected readonly form = this.fb.nonNullable.group({
    weekday: ['1'],
    startTime: ['08:00'],
    endTime: ['12:00'],
    siteId: [''],
    onlineBooking: [true],
    validFrom: [''],
    validTo: [''],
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
    this.resetForm();
    this.formOpen.set(true);
  }

  protected closeForm(): void {
    this.formOpen.set(false);
    this.editingId.set(null);
    this.formError.set(null);
  }

  protected edit(rule: AvailabilityRule): void {
    this.formError.set(null);
    this.error.set(null);
    this.conflicts.set([]);
    this.form.reset({
      weekday: String(rule.weekday),
      startTime: rule.startTime,
      endTime: rule.endTime,
      siteId: rule.siteId,
      onlineBooking: rule.onlineBooking,
      validFrom: rule.validFrom ?? '',
      validTo: rule.validTo ?? '',
    });
    this.selectedActs.set(new Set(rule.actIds));
    this.editingId.set(rule.id);
    this.formOpen.set(true);
  }

  protected toggleAct(id: string, checked: boolean): void {
    const next = new Set(this.selectedActs());
    if (checked) {
      next.add(id);
    } else {
      next.delete(id);
    }
    this.selectedActs.set(next);
  }

  protected async submit(): Promise<void> {
    const raw = this.form.getRawValue();
    const message = this.validate(raw);
    this.formError.set(message);
    if (message) {
      return;
    }
    const establishmentId = this.active.establishmentId();
    if (!establishmentId) {
      return;
    }
    const body: AvailabilityRuleInput = {
      professionalId: this.professionalId(),
      weekday: Number(raw.weekday),
      startTime: raw.startTime,
      endTime: raw.endTime,
      siteId: raw.siteId,
      actIds: [...this.selectedActs()],
      onlineBooking: raw.onlineBooking,
      ...(raw.validFrom ? { validFrom: raw.validFrom } : {}),
      ...(raw.validTo ? { validTo: raw.validTo } : {}),
    };
    const editing = this.editingId();
    const done = await this.run(async () => {
      if (editing) {
        await this.api.invoke(updateAvailabilityRule, { ruleId: editing, 'X-Establishment-Id': establishmentId, body });
      } else {
        await this.api.invoke(createAvailabilityRule, { 'X-Establishment-Id': establishmentId, 'Idempotency-Key': crypto.randomUUID(), body });
      }
    });
    if (done) {
      this.feedback.success(editing ? 'agenda.rules.updated' : 'agenda.rules.created');
      this.closeForm();
      await this.reload(this.professionalId(), establishmentId);
    }
  }

  protected remove(rule: AvailabilityRule): void {
    this.confirm.confirm({
      header: this.transloco.translate('agenda.rules.deleteHeader'),
      message: this.transloco.translate('agenda.rules.deleteMessage'),
      icon: 'warning',
      danger: true,
      accept: () => void this.doRemove(rule),
    });
  }

  protected actLabels(rule: AvailabilityRule): string {
    const labels = new Map(this.references.acts().map((a) => [a.id, a.label]));
    return rule.actIds.map((id) => labels.get(id)).filter((l): l is string => !!l).join(', ');
  }

  protected validityText(rule: AvailabilityRule): string {
    return this.transloco.translate('agenda.rules.validity', { from: rule.validFrom ?? '…', to: rule.validTo ?? '…' });
  }

  protected conflictText(conflict: AvailabilityConflict): string {
    return this.transloco.translate('agenda.rules.conflict', {
      day: this.transloco.translate(`agenda.weekdays.${conflict.weekday}`),
      start: conflict.startTime,
      end: conflict.endTime,
      where: this.transloco.translate(conflict.sameEstablishment ? 'agenda.rules.conflictSame' : 'agenda.rules.conflictOther'),
    });
  }

  private validate(raw: { startTime: string; endTime: string; siteId: string }): string | null {
    if (!raw.startTime || !raw.endTime || raw.startTime >= raw.endTime) {
      return this.transloco.translate('agenda.rules.errors.timeOrder');
    }
    if (!raw.siteId) {
      return this.transloco.translate('agenda.rules.errors.site');
    }
    if (this.selectedActs().size === 0) {
      return this.transloco.translate('agenda.rules.errors.acts');
    }
    return null;
  }

  private resetForm(): void {
    this.form.reset({ weekday: '1', startTime: '08:00', endTime: '12:00', siteId: '', onlineBooking: true, validFrom: '', validTo: '' });
    this.selectedActs.set(new Set());
    this.editingId.set(null);
    this.formError.set(null);
  }

  private async doRemove(rule: AvailabilityRule): Promise<void> {
    const establishmentId = this.active.establishmentId();
    if (!establishmentId) {
      return;
    }
    const done = await this.run(() => this.api.invoke(deleteAvailabilityRule, { ruleId: rule.id, 'X-Establishment-Id': establishmentId }));
    if (done) {
      this.feedback.success('agenda.rules.deleted');
      await this.reload(this.professionalId(), establishmentId);
    }
  }

  private async reload(professionalId: string, establishmentId: string | null): Promise<void> {
    if (!establishmentId || !professionalId) {
      this.rules.set([]);
      return;
    }
    await this.run(async () => {
      this.rules.set(await this.api.invoke(listAvailabilityRules, { 'X-Establishment-Id': establishmentId, professionalId }));
    });
  }

  /** Exécute une action ; en cas d'échec, message traduit dans l'écran et notification, plages en conflit comprises. */
  private async run(action: () => Promise<unknown>): Promise<boolean> {
    this.busy.set(true);
    this.error.set(null);
    this.conflicts.set([]);
    try {
      await action();
      return true;
    } catch (err) {
      const message = httpErrorDetail(err, this.transloco);
      this.error.set(message);
      this.feedback.error(message);
      this.conflicts.set(problemExtension<AvailabilityConflict>(err, 'conflicts'));
      return false;
    } finally {
      this.busy.set(false);
    }
  }
}
