import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { TranslocoPipe } from '@jsverse/transloco';

import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { FORM_FIELD_DEFAULTS, NoticeComponent, PageHeaderComponent } from '@healthy/shared/ui';

import { AgendaReferences } from '../agenda-references';
import { AgendaScope } from '../agenda-scope';
import { AvailabilityRulesComponent } from './availability-rules.component';
import { BlocksComponent } from './blocks.component';

/**
 * Écran « Disponibilités » (US-039, US-040, D9) : plages récurrentes et blocages d'un praticien. Le praticien gère les siens ; le
 * secrétariat et l'administrateur choisissent d'abord le praticien (POL-154). Le droit réel est celui du serveur.
 */
@Component({
  selector: 'hy-availability',
  imports: [MatFormFieldModule, MatInputModule, TranslocoPipe, NoticeComponent, PageHeaderComponent, AvailabilityRulesComponent, BlocksComponent],
  providers: [FORM_FIELD_DEFAULTS],
  template: `
    <section class="availability">
      <app-ui-page-header [title]="'agenda.availabilityTitle' | transloco" [intro]="'agenda.availabilityIntro' | transloco" backLink="/agenda" [backLabel]="'agenda.backToAgenda' | transloco" />

      @if (!scope.ownOnly()) {
        <mat-form-field class="availability__practitioner-field" floatLabel="always">
          <mat-label>{{ 'agenda.practitioner' | transloco }}</mat-label>
          <select matNativeControl class="availability__practitioner" [value]="chosen() ?? ''" (change)="chosen.set($any($event.target).value || null)">
            <option value="">{{ 'agenda.choosePractitioner' | transloco }}</option>
            @for (p of references.practitioners(); track p.id) {
              <option [value]="p.id">{{ p.name }}</option>
            }
          </select>
        </mat-form-field>
      }

      @if (professionalId(); as id) {
        <hy-availability-rules [professionalId]="id" [canManage]="scope.canManage()" />
        <hy-blocks [professionalId]="id" [canManage]="scope.canManage()" />
      } @else if (scope.ownOnly()) {
        <app-ui-notice severity="warning" class="availability__no-id">{{ 'agenda.noProfessionalId' | transloco }}</app-ui-notice>
      } @else {
        <p class="availability__choose">{{ 'agenda.choosePractitioner' | transloco }}</p>
      }
    </section>
  `,
  styles: `
    .availability {
      display: block;
      max-inline-size: 64rem;
      margin: 0 auto;
    }

    .availability__practitioner-field {
      margin-block-end: var(--hy-space-16);
    }

    .availability hy-availability-rules,
    .availability hy-blocks {
      display: block;
      margin-block-end: var(--hy-space-16);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AvailabilityComponent {
  protected readonly scope = inject(AgendaScope);
  protected readonly references = inject(AgendaReferences);
  private readonly active = inject(ActiveEstablishmentService);

  protected readonly chosen = signal<string | null>(null);
  /** Praticien affiché : le sien pour un praticien, le choix de l'utilisateur sinon. */
  protected readonly professionalId = computed(() => (this.scope.ownOnly() ? this.scope.ownProfessionalId() : this.chosen()));

  constructor() {
    effect(() => {
      const id = this.active.establishmentId();
      void this.references.load(id);
      this.chosen.set(null);
    });
  }
}
