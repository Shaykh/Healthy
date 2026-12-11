import { Component, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';

/**
 * En-tête de page : lien de retour éventuel, titre `h1` (ou `h2` selon `level`), introduction courte et actions de page
 * (contenu projeté `[actions]`, aligné à droite).
 */
@Component({
  selector: 'app-ui-page-header',
  imports: [MatIconModule, RouterLink],
  template: `
    <header class="hy-page-header">
      <div class="hy-page-header__main">
        @if (backLink() && backLabel()) {
          <a class="hy-page-header__back" [routerLink]="backLink()">
            <mat-icon aria-hidden="true">arrow_back</mat-icon>{{ backLabel() }}
          </a>
        }
        @if (level() === 1) {
          <h1 class="hy-page-header__title">{{ title() }}</h1>
        } @else {
          <h2 class="hy-page-header__title">{{ title() }}</h2>
        }
        @if (intro()) {
          <p class="hy-page-header__intro">{{ intro() }}</p>
        }
      </div>
      <div class="hy-page-header__actions"><ng-content select="[actions]" /></div>
    </header>
  `,
  styles: `
    .hy-page-header {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-start;
      justify-content: space-between;
      gap: var(--hy-space-16);
      margin-bottom: var(--hy-space-24);
    }

    .hy-page-header__main {
      min-width: 0;
      flex: 1 1 20rem;
    }

    .hy-page-header__back {
      display: inline-flex;
      align-items: center;
      gap: var(--hy-space-4);
      margin-bottom: var(--hy-space-8);
      color: var(--hy-color-text-secondary);
      text-decoration: none;
    }

    .hy-page-header__back:hover {
      text-decoration: underline;
    }

    .hy-page-header__back:focus-visible {
      outline: 2px solid var(--hy-color-border-focus);
      outline-offset: 2px;
    }

    .hy-page-header__title {
      margin: 0 0 var(--hy-space-8);
      font-size: 1.5rem;
      font-weight: 600;
      color: var(--hy-color-text-primary);
    }

    .hy-page-header__intro {
      margin: 0;
      max-width: 48rem;
      line-height: 1.55;
      color: var(--hy-color-text-secondary);
    }

    .hy-page-header__actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-8);
    }
  `,
})
export class PageHeaderComponent {
  /** Titre de la page (`h1`). */
  readonly title = input.required<string>();
  /** Niveau du titre : 1 par défaut ; 2 quand la coque de l'application porte déjà le `h1` (back-office). */
  readonly level = input<1 | 2>(1);
  /** Introduction courte, optionnelle. */
  readonly intro = input<string>();
  /** Cible du lien de retour ; sans `backLabel`, aucun lien n'est affiché. */
  readonly backLink = input<string>();
  /** Libellé du lien de retour. */
  readonly backLabel = input<string>();
}
