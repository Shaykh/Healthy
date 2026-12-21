import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';

import { Favorite } from '@healthy/shared/api';
import { NoticeComponent, StatusBadgeComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../../core/action-feedback';
import { ActionRunner, ActionState } from '../../../core/action-runner';
import { FavoritesService } from '../../../core/favorites.service';

/** Plafond de favoris (RG-028), affiché dans le compteur. */
const FAVORITES_LIMIT = 50;

/**
 * Mes favoris (US-027, RG-028) : les fiches enregistrées. Une fiche qui n'est plus publiée est grisée avec la mention
 * « Indisponible », sans lien vers la fiche, et reste retirable. Écran réservé à un patient connecté.
 */
@Component({
  selector: 'hy-favorites',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, NoticeComponent, StatusBadgeComponent],
  template: `
    <section class="favorites">
      <h1 class="favorites__title">{{ 'directory.favorites.title' | transloco }}</h1>
      <p class="favorites__lead">{{ 'directory.favorites.lead' | transloco }}</p>
      @if (actionError(); as message) {
        <app-ui-notice severity="danger" class="favorites__action-error">{{ message }}</app-ui-notice>
      }
      @if (error(); as message) {
        <app-ui-notice severity="danger" class="favorites__error">
          {{ message }}
          <button mat-button type="button" class="favorites__retry" (click)="reload()">{{ 'directory.common.retry' | transloco }}</button>
        </app-ui-notice>
      } @else if (!favorites.loaded()) {
        <p class="favorites__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
      } @else if (favorites.items().length === 0) {
        <div class="favorites__empty">
          <p>{{ 'directory.favorites.empty' | transloco }}</p>
          <a mat-flat-button class="favorites__search" routerLink="/search">{{ 'directory.favorites.emptyAction' | transloco }}</a>
        </div>
      } @else {
        <p class="favorites__count">{{ 'directory.favorites.count' | transloco: { count: favorites.items().length, limit: limit } }}</p>
        <ul class="favorites__list">
          @for (favorite of favorites.items(); track favorite.id) {
            <li class="favorites__item" [class.favorites__item--unavailable]="favorite.available === false">
              <div class="favorites__main">
                @if (favorite.available === false) {
                  <span class="favorites__name">{{ favorite.displayName }}</span>
                  <app-ui-status-badge class="favorites__unavailable" severity="neutral" [label]="'directory.favorites.unavailable' | transloco" />
                  <span class="favorites__hint">{{ 'directory.favorites.unavailableHint' | transloco }}</span>
                } @else {
                  <a class="favorites__link" [routerLink]="[favorite.targetKind === 'establishment' ? '/directory/establishments' : '/directory/professionals', favorite.targetId]">
                    {{ favorite.displayName }}
                  </a>
                }
                <span class="favorites__kind">{{ (favorite.targetKind === 'establishment' ? 'directory.favorites.establishment' : 'directory.favorites.professional') | transloco }}</span>
              </div>
              <button mat-stroked-button type="button" class="favorites__remove" [disabled]="busy()" (click)="remove(favorite)">
                {{ 'directory.favorites.remove' | transloco }}
              </button>
            </li>
          }
        </ul>
      }
    </section>
  `,
  styles: `
    .favorites {
      max-inline-size: 48rem;
      margin: 0 auto;
    }

    .favorites__title {
      margin: 0 0 var(--hy-space-8);
      font-family: var(--hy-font-family-brand);
      font-weight: var(--hy-font-weight-bold);
      font-size: 2rem;
      color: var(--hy-color-text-primary);
    }

    .favorites__lead,
    .favorites__kind,
    .favorites__hint {
      color: var(--hy-color-text-secondary);
    }

    .favorites__list {
      display: grid;
      gap: var(--hy-space-8);
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .favorites__item {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: var(--hy-space-12);
      padding: var(--hy-space-12) var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
    }

    .favorites__item--unavailable {
      background: var(--hy-color-surface-sunken);
      color: var(--hy-color-text-muted);
    }

    .favorites__main {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-8);
    }

    .favorites__link {
      color: var(--hy-color-text-link);
      font-weight: var(--hy-font-weight-semibold);
    }

    .favorites__empty {
      padding: var(--hy-space-24);
      border: 1px dashed var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      text-align: center;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FavoritesComponent implements OnInit {
  protected readonly favorites = inject(FavoritesService);
  private readonly runner = inject(ActionRunner);
  private readonly feedback = inject(ActionFeedback);

  protected readonly limit = FAVORITES_LIMIT;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);
  private readonly state: ActionState = { busy: this.busy, error: this.error };
  private readonly actionState: ActionState = { busy: this.busy, error: this.actionError };

  ngOnInit(): void {
    void this.reload();
  }

  protected async reload(): Promise<void> {
    await this.runner.run(this.state, () => this.favorites.load());
  }

  protected async remove(favorite: Favorite): Promise<void> {
    if (await this.runner.run(this.actionState, () => this.favorites.remove(favorite))) {
      this.feedback.success('directory.common.favoriteRemoved');
    }
  }
}
