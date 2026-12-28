import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';

import { DirectoryEntry } from '@healthy/shared/api';
import { StatusBadgeComponent, XofPipe } from '@healthy/shared/ui';

import { DirectoryReferentials } from '../directory-referentials';

/** Adresse de la fiche publique d'un résultat (US-023, US-024). */
export const recordLink = (entry: Pick<DirectoryEntry, 'kind' | 'id'>): string[] => [
  entry.kind === 'establishment' ? '/directory/establishments' : '/directory/professionals',
  entry.id as string,
];

/**
 * Carte d'un résultat de recherche : nom, nature, spécialités, lieu (commune, quartier, point de repère), distance, tarif « à
 * partir de » (RG-025), badges « vérifié » (RG-026) et « CMU acceptée » (D9) ; l'information n'est jamais portée par la couleur
 * seule. Les champs absents (mode « données réduites ») ne sont pas affichés.
 */
@Component({
  selector: 'hy-result-card',
  imports: [XofPipe, RouterLink, TranslocoPipe, StatusBadgeComponent],
  template: `
    <article class="result-card__body">
      <h3 class="result-card__name">
        <a class="result-card__link" [routerLink]="link()">{{ entry().displayName }}</a>
      </h3>
      <p class="result-card__kind">{{ (entry().kind === 'establishment' ? 'directory.card.establishment' : 'directory.card.professional') | transloco }}</p>
      @if (specialties(); as text) {
        <p class="result-card__specialties">{{ text }}</p>
      }
      <p class="result-card__place">
        {{ place() }}
        @if (entry().landmark) {
          <span class="result-card__landmark">{{ 'directory.card.landmark' | transloco: { landmark: entry().landmark } }}</span>
        }
      </p>
      <p class="result-card__facts">
        @if (distance(); as d) {
          <span class="result-card__distance">{{ d.key | transloco: { value: d.value } }}</span>
        }
        @if (entry().feeMinXof !== undefined) {
          <span class="result-card__fee">{{ 'directory.card.feeFrom' | transloco: { fee: (entry().feeMinXof | xof) } }}</span>
        }
      </p>
      <p class="result-card__badges">
        @if (entry().verified) {
          <app-ui-status-badge class="result-card__verified" severity="success" [label]="'directory.card.verified' | transloco" />
        }
        @if (entry().acceptsCmu) {
          <app-ui-status-badge class="result-card__cmu" severity="info" [label]="'directory.card.cmu' | transloco" />
        }
      </p>
    </article>
  `,
  styles: `
    :host {
      display: block;
    }

    .result-card__body > * {
      margin: 0 0 var(--hy-space-4);
    }

    .result-card__name {
      font-size: 1.125rem;
      font-weight: var(--hy-font-weight-semibold);
    }

    .result-card__link {
      color: var(--hy-color-text-link);
    }

    .result-card__kind,
    .result-card__place,
    .result-card__specialties {
      color: var(--hy-color-text-secondary);
    }

    .result-card__landmark {
      display: block;
      color: var(--hy-color-text-muted);
    }

    .result-card__facts {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-12);
      font-weight: var(--hy-font-weight-medium);
    }

    .result-card__badges {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-8);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ResultCardComponent {
  private readonly referentials = inject(DirectoryReferentials);

  readonly entry = input.required<DirectoryEntry>();

  protected readonly link = computed(() => recordLink(this.entry()));

  protected readonly specialties = computed(() =>
    (this.entry().specialties ?? []).map((code) => this.referentials.label('specialties', code)).join(', '),
  );

  protected readonly place = computed(() => {
    const entry = this.entry();
    return [this.referentials.label('neighbourhoods', entry.neighbourhood), this.referentials.label('communes', entry.commune)]
      .filter((part) => part !== '')
      .join(', ');
  });

  /** Distance à la position fournie : mètres sous 1 km, sinon kilomètres à une décimale. */
  protected readonly distance = computed(() => {
    const meters = this.entry().distanceMeters;
    if (meters === undefined) {
      return null;
    }
    return meters < 1000
      ? { key: 'directory.card.distanceM', value: String(Math.round(meters)) }
      : { key: 'directory.card.distanceKm', value: String(Math.round(meters / 100) / 10) };
  });
}
