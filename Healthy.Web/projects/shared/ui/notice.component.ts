import { Component, computed, input } from '@angular/core';

import type { Severity } from './status-badge.component';

/**
 * Encadré de message coloré (conteneur et texte de la charte). Le rôle ARIA est `alert` pour `danger`,
 * `status` sinon, sauf si `role` est fourni.
 */
@Component({
  selector: 'app-ui-notice',
  template: `
    <div class="hy-notice" [attr.data-severity]="severity()" [attr.role]="effectiveRole()">
      <ng-content />
    </div>
  `,
  styles: `
    :host {
      display: block;
    }

    .hy-notice {
      margin: 0 0 var(--hy-space-12);
      padding: var(--hy-space-12) var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      line-height: 1.5;
      background: var(--hy-color-surface-sunken);
      color: var(--hy-color-text-primary);
    }

    .hy-notice[data-severity='success'] {
      border-color: var(--hy-color-success-border);
      background: var(--hy-color-success-container);
      color: var(--hy-color-success-text);
    }

    .hy-notice[data-severity='info'] {
      border-color: var(--hy-color-info-border);
      background: var(--hy-color-info-container);
      color: var(--hy-color-info-text);
    }

    .hy-notice[data-severity='warning'] {
      border-color: var(--hy-color-warning-border);
      background: var(--hy-color-warning-container);
      color: var(--hy-color-warning-text);
    }

    .hy-notice[data-severity='danger'] {
      border-color: var(--hy-color-danger-border);
      background: var(--hy-color-danger-container);
      color: var(--hy-color-danger-text);
    }
  `,
})
export class NoticeComponent {
  /** Sévérité de l'encadré. */
  readonly severity = input<Severity>('info');
  /** Rôle ARIA explicite ; par défaut `alert` pour `danger`, `status` sinon. */
  readonly role = input<string>();

  protected readonly effectiveRole = computed(() => this.role() ?? (this.severity() === 'danger' ? 'alert' : 'status'));
}
