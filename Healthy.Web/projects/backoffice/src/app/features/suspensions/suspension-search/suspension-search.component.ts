import { afterNextRender, ChangeDetectionStrategy, Component, computed, ElementRef, inject, Injector, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatTableModule } from '@angular/material/table';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { httpErrorDetail } from '@healthy/shared/http';
import {
  EmptyStateComponent,
  FORM_FIELD_DEFAULTS,
  NotificationService,
  PageHeaderComponent,
  SectionCardComponent,
  StatusBadgeComponent,
  statusSeverity,
} from '@healthy/shared/ui';
import type { SubjectKind } from '../../verifications/verifications.service';
import { MIN_SEARCH_LENGTH, SuspensionsService, type SuspensionTarget } from '../suspensions.service';

/**
 * Suspension d'un professionnel ou d'un établissement (US-014 critère 1, RG-015) : recherche par identifiant, par nom ou (professionnel)
 * par e-mail, quel que soit le statut du compte (RCT-12-20) ; motif obligatoire, date de fin facultative, option d'annulation des rendez-vous à venir ; levée d'une suspension.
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
    MatTableModule,
    TranslocoPipe,
    EmptyStateComponent,
    PageHeaderComponent,
    SectionCardComponent,
    StatusBadgeComponent,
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
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  /** Sévérité du badge d'un statut (règle 4 de la présentation des écrans). */
  readonly severity = statusSeverity;
  readonly kind = signal<SubjectKind>('professional');
  /** Colonnes du tableau : l'e-mail n'existe que pour un professionnel. */
  readonly columns = computed(() => (this.kind() === 'professional' ? ['name', 'email', 'status', 'actions'] : ['name', 'status', 'actions']));
  readonly query = new FormControl('', { nonNullable: true });
  readonly results = signal<SuspensionTarget[]>([]);
  /** Vrai après une recherche aboutie (distingue « aucun résultat » de « pas encore cherché »). */
  readonly searched = signal(false);
  /** Vrai quand la dernière saisie comptait moins de {@link MIN_SEARCH_LENGTH} caractères : message local, aucun appel. */
  readonly queryTooShort = signal(false);
  readonly selected = signal<SuspensionTarget | null>(null);
  readonly busy = signal(false);

  /** Libellé d'un statut connu de la file ou du dossier ; le code brut s'il n'est pas traduit. */
  statusLabel(status: string): string {
    const key = `verifications.status.${status}`;
    const label = this.transloco.translate(key);
    return label === key ? status : label;
  }
  /** Formulaire de suspension affiché à la demande (bouton « Suspendre »), sous le nom du compte sélectionné. */
  readonly suspensionFormOpen = signal(false);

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
    this.queryTooShort.set(false);
    this.clearSelection();
  }

  /** Lance la recherche ; moins de 2 caractères : message local et aucun appel. */
  async search(): Promise<void> {
    const text = this.query.value.trim();
    this.queryTooShort.set(text.length < MIN_SEARCH_LENGTH);
    if (text.length < MIN_SEARCH_LENGTH) {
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

  /** Choisit le sujet à suspendre ou à réhabiliter ; un formulaire ouvert pour le compte précédent est refermé. */
  select(target: SuspensionTarget): void {
    this.resetForm();
    this.selected.set(target);
  }

  /** Abandonne la sélection (et referme le formulaire). */
  clearSelection(): void {
    this.selected.set(null);
    this.resetForm();
  }

  /** Affiche le formulaire de suspension (vide) et place le focus sur le motif. */
  openSuspensionForm(): void {
    this.suspensionFormOpen.set(true);
    this.focusAfterRender('.suspensions__form textarea');
  }

  /** Referme le formulaire, efface la saisie et rend le focus au bouton « Suspendre ». */
  closeSuspensionForm(): void {
    this.resetForm();
    this.focusAfterRender('[data-testid="open-suspension"]');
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

  private resetForm(): void {
    this.form.reset();
    this.suspensionFormOpen.set(false);
  }

  /** Donne le focus à l'élément visé une fois le prochain rendu terminé (le formulaire ou le bouton n'existe qu'à ce moment). */
  private focusAfterRender(selector: string): void {
    afterNextRender(() => (this.host.querySelector(selector) as HTMLElement).focus(), { injector: this.injector });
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
