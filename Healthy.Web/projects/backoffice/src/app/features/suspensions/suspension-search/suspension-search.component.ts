import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { httpErrorDetail } from '@healthy/shared/http';
import { FORM_FIELD_DEFAULTS, NotificationService } from '@healthy/shared/ui';
import type { SubjectKind } from '../../verifications/verifications.service';
import { SuspensionsService, type SuspensionTarget } from '../suspensions.service';

/**
 * Suspension d'un professionnel ou d'un établissement (US-014 critère 1, RG-015) : recherche par identifiant ou par nom,
 * motif obligatoire, date de fin facultative, option d'annulation des rendez-vous à venir ; levée d'une suspension.
 */
@Component({
  selector: 'app-suspension-search',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    TranslocoPipe,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './suspension-search.component.html',
  styleUrl: './suspension-search.component.scss',
})
export class SuspensionSearchComponent {
  private readonly api = inject(SuspensionsService);
  private readonly messages = inject(NotificationService);
  private readonly transloco = inject(TranslocoService);

  readonly kind = signal<SubjectKind>('professional');
  readonly query = new FormControl('', { nonNullable: true });
  readonly results = signal<SuspensionTarget[]>([]);
  /** Vrai après une recherche aboutie (distingue « aucun résultat » de « pas encore cherché »). */
  readonly searched = signal(false);
  readonly selected = signal<SuspensionTarget | null>(null);
  readonly busy = signal(false);

  readonly form = new FormGroup({
    reason: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, (c) => (String(c.value).trim() === '' ? { required: true } : null)],
    }),
    until: new FormControl('', { nonNullable: true }),
    cancelUpcomingAppointments: new FormControl(false, { nonNullable: true }),
  });

  /** Change la nature du sujet recherché et efface les résultats. */
  setKind(kind: SubjectKind): void {
    this.kind.set(kind);
    this.results.set([]);
    this.searched.set(false);
    this.clearSelection();
  }

  /** Lance la recherche ; une saisie vide n'appelle rien. */
  async search(): Promise<void> {
    const text = this.query.value.trim();
    if (!text) {
      return;
    }
    this.clearSelection();
    this.busy.set(true);
    try {
      this.results.set(await this.api.find(this.kind(), text));
      this.searched.set(true);
    } catch (err) {
      this.fail(err);
    } finally {
      this.busy.set(false);
    }
  }

  /** Choisit le sujet à suspendre ou à réhabiliter. */
  select(target: SuspensionTarget): void {
    this.form.reset();
    this.selected.set(target);
  }

  /** Abandonne la sélection. */
  clearSelection(): void {
    this.selected.set(null);
    this.form.reset();
  }

  /** Suspend le sujet choisi ; sans motif, rien n'est envoyé. */
  async submitSuspension(): Promise<void> {
    const target = this.selected();
    this.form.markAllAsTouched();
    if (!target || this.form.invalid) {
      return;
    }
    const { reason, until, cancelUpcomingAppointments } = this.form.getRawValue();
    this.busy.set(true);
    try {
      await this.api.suspend(target.kind, target.id, {
        reason: reason.trim(),
        ...(until ? { until } : {}),
        cancelUpcomingAppointments,
      });
      this.done('suspensions.suspended', target);
    } catch (err) {
      this.fail(err);
    } finally {
      this.busy.set(false);
    }
  }

  /** Lève la suspension du sujet choisi. */
  async lift(): Promise<void> {
    const target = this.selected();
    if (!target) {
      return;
    }
    this.busy.set(true);
    try {
      await this.api.lift(target.kind, target.id);
      this.done('suspensions.lifted', target);
    } catch (err) {
      this.fail(err);
    } finally {
      this.busy.set(false);
    }
  }

  private done(key: string, target: SuspensionTarget): void {
    this.messages.add({ severity: 'success', summary: this.transloco.translate(key), detail: target.name });
    this.clearSelection();
    this.results.set([]);
    this.searched.set(false);
  }

  private fail(err: unknown): void {
    this.messages.add({
      severity: 'error',
      summary: this.transloco.translate('suspensions.errorTitle'),
      detail: httpErrorDetail(err, this.transloco),
      life: 8000,
    });
  }
}
