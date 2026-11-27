import { Component, input, ChangeDetectionStrategy } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';

/** Élément du fil d'Ariane ; sans `routerLink`, l'élément est la page courante. */
export interface BreadcrumbItem {
  label: string;
  routerLink?: string;
}

/**
 * Fil d'Ariane accessible : `nav` étiqueté, liste ordonnée, lien d'accueil à icône (étiquette accessible),
 * `aria-current="page"` sur le dernier élément sans lien.
 */
@Component({
  selector: 'app-ui-breadcrumb',
  imports: [MatIconModule, RouterLink],
  template: `
    <nav [attr.aria-label]="navAriaLabel()">
      <ol class="hd-breadcrumb__list">
        <li class="hd-breadcrumb__item">
          <a
            class="hd-breadcrumb__link hd-breadcrumb__home"
            [routerLink]="homeLink()"
            [attr.aria-label]="homeAriaLabel()"
          >
            <mat-icon aria-hidden="true">home</mat-icon>
          </a>
        </li>
        @for (item of items(); track $index) {
          <li class="hd-breadcrumb__item">
            <mat-icon class="hd-breadcrumb__separator" aria-hidden="true">chevron_right</mat-icon>
            @if (item.routerLink) {
              <a class="hd-breadcrumb__link" [routerLink]="item.routerLink">{{ item.label }}</a>
            } @else {
              <span class="hd-breadcrumb__current" aria-current="page">{{ item.label }}</span>
            }
          </li>
        }
      </ol>
    </nav>
  `,
  changeDetection: ChangeDetectionStrategy.Eager,
  styles: `
    .hd-breadcrumb__list {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .hd-breadcrumb__item {
      display: flex;
      align-items: center;
      gap: 0.25rem;
    }

    .hd-breadcrumb__link {
      display: inline-flex;
      align-items: center;
      color: var(--hd-text-muted);
      text-decoration: none;
      border-radius: var(--hd-radius);
    }

    .hd-breadcrumb__link:hover {
      color: var(--hd-text);
      text-decoration: underline;
    }

    .hd-breadcrumb__link:focus-visible {
      outline: 2px solid var(--mat-sys-primary);
      outline-offset: 2px;
    }

    .hd-breadcrumb__separator {
      color: var(--hd-text-muted);
    }

    .hd-breadcrumb__current {
      color: var(--hd-text);
      font-weight: 600;
    }
  `,
})
export class BreadcrumbComponent {
  readonly items = input<BreadcrumbItem[]>([]);
  readonly homeLink = input('/');
  readonly navAriaLabel = input('Breadcrumb');
  readonly homeAriaLabel = input('Home');
}
