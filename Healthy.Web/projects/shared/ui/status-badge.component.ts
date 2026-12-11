import { Component, input } from '@angular/core';

/** Sévérité d'un badge de statut ou d'un encadré (rôles de la charte `--hy-color-*`). */
export type Severity = 'success' | 'info' | 'warning' | 'danger' | 'neutral';

/**
 * Badge de statut (forme de `hd-tag` du tableau de bord) : le texte est toujours affiché,
 * la couleur ne porte jamais seule l'information.
 */
@Component({
  selector: 'app-ui-status-badge',
  template: `<span class="hy-status-badge" [attr.data-severity]="severity()">{{ label() }}</span>`,
  styles: `
    .hy-status-badge {
      display: inline-block;
      padding: 0.15rem 0.6rem;
      border-radius: 999px;
      font-size: 0.75rem;
      font-weight: 600;
      line-height: 1.4;
      background: var(--hy-color-surface-sunken);
      color: var(--hy-color-text-secondary);
    }

    .hy-status-badge[data-severity='success'] {
      background: var(--hy-color-success-container);
      color: var(--hy-color-success-text);
    }

    .hy-status-badge[data-severity='info'] {
      background: var(--hy-color-info-container);
      color: var(--hy-color-info-text);
    }

    .hy-status-badge[data-severity='warning'] {
      background: var(--hy-color-warning-container);
      color: var(--hy-color-warning-text);
    }

    .hy-status-badge[data-severity='danger'] {
      background: var(--hy-color-danger-container);
      color: var(--hy-color-danger-text);
    }
  `,
})
export class StatusBadgeComponent {
  /** Texte affiché (déjà traduit). */
  readonly label = input.required<string>();
  /** Sévérité ; `neutral` par défaut. */
  readonly severity = input<Severity>('neutral');
}
