import { Component, input } from '@angular/core';

/** Libellé et valeur d'une information en lecture. */
export interface InfoItem {
  label: string;
  value: string | null | undefined;
}

/**
 * Informations en lecture : liste de description `dl` en grille (deux colonnes sur grand écran, une sur petit),
 * libellé en petites capitales, valeur en texte principal ; une valeur absente affiche `emptyLabel` en gris.
 */
@Component({
  selector: 'app-ui-info-list',
  template: `
    <dl class="hy-info-list">
      @for (item of items(); track $index) {
        <div class="hy-info-list__item">
          <dt class="hy-info-list__label">{{ item.label }}</dt>
          @if (item.value?.trim()) {
            <dd class="hy-info-list__value">{{ item.value }}</dd>
          } @else {
            <dd class="hy-info-list__value hy-info-list__value--empty">{{ emptyLabel() }}</dd>
          }
        </div>
      }
    </dl>
  `,
  styles: `
    .hy-info-list {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(min(100%, 18rem), 1fr));
      gap: var(--hy-space-16) var(--hy-space-24);
      margin: 0;
    }

    .hy-info-list__label {
      font-size: 0.75rem;
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.06em;
      color: var(--hy-color-text-secondary);
    }

    .hy-info-list__value {
      margin: var(--hy-space-4) 0 0;
      overflow-wrap: anywhere;
      color: var(--hy-color-text-primary);
    }

    .hy-info-list__value--empty {
      color: var(--hy-color-text-muted);
    }
  `,
})
export class InfoListComponent {
  /** Informations à afficher, dans l'ordre. */
  readonly items = input.required<InfoItem[]>();
  /** Texte d'une valeur absente (« Non renseigné »). */
  readonly emptyLabel = input<string>('');
}
