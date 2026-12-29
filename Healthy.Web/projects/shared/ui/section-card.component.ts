import { Component, input } from '@angular/core';
import { MatCardModule } from '@angular/material/card';

let nextId = 0;

/**
 * Section de page en carte Material à bordure : titre `h2` (ou `h3` selon `level`), introduction optionnelle, action d'en-tête
 * (contenu projeté `[actions]`, aligné à droite du titre) et contenu principal.
 */
@Component({
  selector: 'app-ui-section-card',
  imports: [MatCardModule],
  template: `
    <section class="hy-section-card" [attr.aria-labelledby]="headingId">
      <mat-card appearance="outlined">
        <!-- Pas de mat-card-header : il ajoute un bloc vide devant le titre, qui le décale vers le centre (ANO-17-009). -->
        <div class="hy-section-card__header">
          @if (level() === 2) {
            <h2 class="hy-section-card__title" [id]="headingId">{{ title() }}@if (required()) {<span class="hy-required-marker" aria-hidden="true">*</span>}</h2>
          } @else {
            <h3 class="hy-section-card__title" [id]="headingId">{{ title() }}@if (required()) {<span class="hy-required-marker" aria-hidden="true">*</span>}</h3>
          }
          <div class="hy-section-card__actions"><ng-content select="[actions]" /></div>
        </div>
        <mat-card-content>
          @if (intro()) {
            <p class="hy-section-card__intro">{{ intro() }}</p>
          }
          <ng-content />
        </mat-card-content>
      </mat-card>
    </section>
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: var(--hy-space-16);
    }

    .hy-section-card__header {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: var(--hy-space-8);
      padding: var(--hy-space-16) var(--hy-space-16) 0;
    }

    .hy-section-card__title {
      margin: 0;
      font-size: 1.125rem;
      font-weight: 600;
      color: var(--hy-color-text-primary);
    }

    .hy-section-card__actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-8);
    }

    .hy-section-card__intro {
      margin: var(--hy-space-8) 0 var(--hy-space-16);
      max-width: 48rem;
      line-height: 1.55;
      color: var(--hy-color-text-secondary);
    }

    mat-card-content {
      padding-top: var(--hy-space-16);
    }
  `,
})
export class SectionCardComponent {
  /** Titre de la section (`h2`). */
  readonly title = input.required<string>();
  /** Introduction optionnelle. */
  readonly intro = input<string>();
  /** Niveau du titre : 2 par défaut ; 3 sous un titre de page de niveau 2 (back-office). */
  readonly level = input<2 | 3>(2);
  /** Ajoute le marqueur « * » (pièce ou champ obligatoire) après le titre. */
  readonly required = input(false);
  /** Identifiant du titre, qui étiquette la section. */
  protected readonly headingId = `hy-section-${nextId++}`;
}
