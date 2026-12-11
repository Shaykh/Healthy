import { Component, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

/** État vide : icône, message et, en contenu projeté, l'action éventuelle. */
@Component({
  selector: 'app-ui-empty-state',
  imports: [MatIconModule],
  template: `
    <div class="hy-empty-state">
      <mat-icon class="hy-empty-state__icon" aria-hidden="true">{{ icon() }}</mat-icon>
      <p class="hy-empty-state__message">{{ message() }}</p>
      <ng-content />
    </div>
  `,
  styles: `
    .hy-empty-state {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: var(--hy-space-8);
      padding: var(--hy-space-24) var(--hy-space-16);
      text-align: center;
      color: var(--hy-color-text-secondary);
    }

    .hy-empty-state__icon {
      width: 2.5rem;
      height: 2.5rem;
      font-size: 2.5rem;
      color: var(--hy-color-text-muted);
    }

    .hy-empty-state__message {
      margin: 0;
    }
  `,
})
export class EmptyStateComponent {
  /** Nom de l'icône Material Symbols. */
  readonly icon = input.required<string>();
  /** Message (déjà traduit). */
  readonly message = input.required<string>();
}
