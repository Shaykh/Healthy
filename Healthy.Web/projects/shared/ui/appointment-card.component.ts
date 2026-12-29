import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Appointment } from '@healthy/shared/api';

import { abidjanDateLong, abidjanTime } from './abidjan-time';
import { appointmentStatusPresentation } from './appointment-status';

/**
 * Carte d'un rendez-vous (« AppointmentCard », spécifications § 5) : statut en couleur, icône **et** mot, date et heures d'Abidjan
 * (RG-048), praticien, lieu, acte, code et, au besoin, la personne concernée. Les actions (lien, boutons) sont projetées.
 * Le praticien et le lieu sont des liens vers leur fiche quand l'appelant fournit la route (web patient) ; sinon du texte (portail pro).
 * Aucune donnée de santé ni nom de patient ajouté par le composant : l'appelant fournit les noms.
 */
@Component({
  selector: 'app-ui-appointment-card',
  imports: [MatIconModule, RouterLink, TranslocoPipe],
  template: `
    <article class="appointment-card" [attr.data-severity]="presentation().severity">
      <p class="appointment-card__status" [attr.data-severity]="presentation().severity">
        <mat-icon class="appointment-card__icon" aria-hidden="true">{{ presentation().icon }}</mat-icon>
        <span>{{ 'ui.appointmentStatus.' + (appointment().status ?? 'pending') | transloco }}</span>
      </p>
      @if (when(); as text) {
        <p class="appointment-card__when">{{ text }}</p>
      }
      @if (personName()) {
        <p class="appointment-card__person">{{ 'ui.appointmentCard.person' | transloco: { name: personName() } }}</p>
      }
      @if (practitionerName() ?? appointment().professionalDisplayName; as name) {
        <p class="appointment-card__practitioner">
          @if (practitionerLink(); as link) {
            <a class="appointment-card__link" [routerLink]="link">{{ name }}</a>
          } @else {
            {{ name }}
          }
        </p>
      }
      @if (siteName() ?? appointment().siteName; as site) {
        <p class="appointment-card__site">
          @if (siteLink(); as link) {
            <a class="appointment-card__link" [routerLink]="link">{{ site }}</a>
          } @else {
            {{ site }}
          }
        </p>
      }
      @if (appointment().actLabel; as act) {
        <p class="appointment-card__act">{{ act }}</p>
      }
      @if (appointment().code; as code) {
        <p class="appointment-card__code">{{ 'ui.appointmentCard.code' | transloco: { code } }}</p>
      }
      <div class="appointment-card__actions"><ng-content /></div>
    </article>
  `,
  styles: `
    .appointment-card {
      display: grid;
      gap: var(--hy-space-4);
      padding: var(--hy-space-12) var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-inline-start-width: 4px;
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
      color: var(--hy-color-text-primary);
      overflow-wrap: anywhere;
    }

    .appointment-card[data-severity='success'] {
      border-inline-start-color: var(--hy-color-success-solid);
    }

    .appointment-card[data-severity='info'] {
      border-inline-start-color: var(--hy-color-info-solid);
    }

    .appointment-card[data-severity='warning'] {
      border-inline-start-color: var(--hy-color-warning-solid);
    }

    .appointment-card[data-severity='danger'] {
      border-inline-start-color: var(--hy-color-danger-solid);
    }

    .appointment-card p {
      margin: 0;
    }

    .appointment-card__status {
      display: inline-flex;
      justify-self: start;
      align-items: center;
      gap: var(--hy-space-4);
      padding: 0 var(--hy-space-8);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-sunken);
      color: var(--hy-color-text-secondary);
      font-weight: var(--hy-font-weight-bold);
    }

    .appointment-card__status[data-severity='success'] {
      background: var(--hy-color-success-container);
      color: var(--hy-color-success-text);
    }

    .appointment-card__status[data-severity='info'] {
      background: var(--hy-color-info-container);
      color: var(--hy-color-info-text);
    }

    .appointment-card__status[data-severity='warning'] {
      background: var(--hy-color-warning-container);
      color: var(--hy-color-warning-text);
    }

    .appointment-card__status[data-severity='danger'] {
      background: var(--hy-color-danger-container);
      color: var(--hy-color-danger-text);
    }

    .appointment-card__icon {
      inline-size: 1.25rem;
      block-size: 1.25rem;
      font-size: 1.25rem;
    }

    .appointment-card__when {
      font-weight: var(--hy-font-weight-bold);
    }

    .appointment-card__code,
    .appointment-card__act,
    .appointment-card__site {
      color: var(--hy-color-text-secondary);
    }

    .appointment-card__link {
      color: var(--hy-color-text-link);
    }

    .appointment-card__actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-8);
    }

    .appointment-card__actions:empty {
      display: none;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppointmentCardComponent {
  private readonly transloco = inject(TranslocoService);
  private readonly lang = signal(this.transloco.getActiveLang());

  readonly appointment = input.required<Appointment>();
  /** Nom du praticien ; par défaut celui du rendez-vous. */
  readonly practitionerName = input<string>();
  /** Nom du lieu ; par défaut celui du rendez-vous. */
  readonly siteName = input<string>();
  /** Route de la fiche du praticien ; absente, le nom reste du texte. */
  readonly practitionerLink = input<readonly string[]>();
  /** Route de la fiche de l'établissement ; absente, le lieu reste du texte. */
  readonly siteLink = input<readonly string[]>();
  /** Personne concernée (déjà prête à afficher) ; absente, aucune ligne. */
  readonly personName = input<string>();

  protected readonly presentation = computed(() => appointmentStatusPresentation(this.appointment().status));
  protected readonly when = computed(() => {
    const { start, end } = this.appointment();
    if (!start) {
      return '';
    }
    const lang = this.lang();
    const time = abidjanTime(start, lang) + (end ? `–${abidjanTime(end, lang)}` : '');
    return `${abidjanDateLong(start, lang)}, ${time}`;
  });

  constructor() {
    this.transloco.langChanges$.subscribe((lang) => this.lang.set(lang));
  }
}
