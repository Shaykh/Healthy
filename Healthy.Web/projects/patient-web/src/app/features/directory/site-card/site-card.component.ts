import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { PublicSite } from '@healthy/shared/api';
import { MapComponent, MapMarker } from '@healthy/shared/map';

import { ActionFeedback } from '../../../core/action-feedback';
import { ReducedData } from '../../../core/reduced-data';
import { DIRECTORY_CONFIG } from '../directory-config';
import { DirectoryReferentials } from '../directory-referentials';
import { isMobileDevice, ItineraryAction, itineraryFor } from '../directory-links';

/** Horaires d'un site : le texte libre saisi par l'établissement (`text`), sinon les valeurs de l'objet, séparées par des virgules. */
function hoursText(hours: PublicSite['openingHours']): string {
  if (!hours) {
    return '';
  }
  const text = (hours as Record<string, unknown>)['text'];
  if (typeof text === 'string') {
    return text.trim();
  }
  return Object.values(hours)
    .filter((value): value is string => typeof value === 'string' && value.trim() !== '')
    .join(', ');
}

/**
 * Lieu d'une fiche publique (US-023, US-024) : nom, établissement, commune, adresse, point de repère, horaires, itinéraire
 * (US-025, D11 : `geo:` sur mobile, lien de cartes en ligne sinon ; sans position, adresse et point de repère copiés) et
 * carte du site (D12) ; en mode « données réduites », aucune carte ni tuile.
 */
@Component({
  selector: 'hy-site-card',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, MapComponent],
  template: `
    <article class="site-card">
      <h3 class="site-card__name">{{ site().name }}</h3>
      @if (site().establishmentName; as establishment) {
        <p class="site-card__establishment">
          @if (establishmentLink() && site().establishmentId) {
            <a class="site-card__establishment-link" [routerLink]="['/directory/establishments', site().establishmentId]">{{ establishment }}</a>
          } @else {
            {{ establishment }}
          }
        </p>
      }
      <dl class="site-card__details">
        <div>
          <dt>{{ 'directory.common.address' | transloco }}</dt>
          <dd class="site-card__address">{{ address() || ('directory.common.noAddress' | transloco) }}</dd>
        </div>
        @if (site().landmark) {
          <div>
            <dt>{{ 'directory.common.landmark' | transloco }}</dt>
            <dd class="site-card__landmark">{{ site().landmark }}</dd>
          </div>
        }
        <div>
          <dt>{{ 'directory.common.hours' | transloco }}</dt>
          <dd class="site-card__hours">{{ hours() || ('directory.common.noHours' | transloco) }}</dd>
        </div>
      </dl>
      @if (itinerary(); as action) {
        @if (action.kind === 'link') {
          <a mat-stroked-button class="site-card__itinerary" [href]="action.url" target="_blank" rel="noopener noreferrer">
            {{ 'directory.common.itinerary' | transloco }}
          </a>
        } @else {
          <button mat-stroked-button type="button" class="site-card__itinerary" (click)="copy(action.text)">
            {{ 'directory.common.itinerary' | transloco }}
          </button>
        }
      }
      @if (marker(); as m) {
        @if (reduced.enabled()) {
          <p class="site-card__map-disabled">{{ 'directory.common.mapDisabled' | transloco }}</p>
        } @else {
          <app-ui-map
            class="site-card__map"
            [markers]="[m]"
            [ariaLabel]="'directory.common.mapAria' | transloco"
            [errorLabel]="'directory.common.mapError' | transloco"
          />
        }
      }
    </article>
  `,
  styles: `
    :host {
      display: block;
    }

    .site-card {
      padding: var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
    }

    .site-card__name {
      margin: 0 0 var(--hy-space-4);
    }

    .site-card__establishment {
      margin: 0 0 var(--hy-space-8);
      color: var(--hy-color-text-secondary);
    }

    .site-card__establishment-link {
      color: var(--hy-color-text-link);
    }

    .site-card__details {
      display: grid;
      gap: var(--hy-space-8);
      margin: 0 0 var(--hy-space-12);
    }

    .site-card__details dt {
      font-size: 0.75rem;
      font-weight: var(--hy-font-weight-semibold);
      text-transform: uppercase;
      color: var(--hy-color-text-secondary);
    }

    .site-card__details dd {
      margin: 0;
    }

    /* Pas de hauteur fixe : le canevas partagé a une hauteur minimale de 20rem ; une hauteur plus petite le ferait déborder de la fiche. */
    .site-card__map {
      display: block;
      margin-block-start: var(--hy-space-12);
    }

    .site-card__map-disabled {
      margin: var(--hy-space-12) 0 0;
      color: var(--hy-color-text-secondary);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SiteCardComponent {
  private readonly config = inject(DIRECTORY_CONFIG);
  private readonly feedback = inject(ActionFeedback);
  private readonly transloco = inject(TranslocoService);
  private readonly referentials = inject(DirectoryReferentials);
  protected readonly reduced = inject(ReducedData);

  readonly site = input.required<PublicSite>();
  /** Le nom de l'établissement mène à sa fiche (fiche d'un praticien) ; faux sur la fiche de l'établissement lui-même. */
  readonly establishmentLink = input(false);

  protected readonly address = computed(() => {
    const site = this.site();
    return [site.addressLine, this.referentials.label('neighbourhoods', site.neighbourhood), this.referentials.label('communes', site.commune)]
      .filter((part): part is string => !!part)
      .join(', ');
  });
  protected readonly hours = computed(() => hoursText(this.site().openingHours));

  protected readonly itinerary = computed<ItineraryAction>(() => {
    const site = this.site();
    return itineraryFor(
      { latitude: site.location?.latitude, longitude: site.location?.longitude, addressLine: site.addressLine, landmark: site.landmark, name: site.name },
      { mobile: isMobileDevice(navigator.userAgent), directionsUrl: this.config.directionsUrl },
    );
  });

  protected readonly marker = computed<MapMarker | null>(() => {
    const site = this.site();
    return site.location ? { id: site.id, latitude: site.location.latitude, longitude: site.location.longitude, label: site.name } : null;
  });

  /** Copie l'adresse et le point de repère d'un site sans position (US-025). */
  protected async copy(text: string): Promise<void> {
    if (text === '') {
      this.feedback.error(this.transloco.translate('directory.common.itineraryNothing'));
      return;
    }
    try {
      await navigator.clipboard.writeText(text);
      this.feedback.success('directory.common.itineraryCopied', { text });
    } catch {
      this.feedback.error(this.transloco.translate('directory.common.copyFailed'));
    }
  }
}
