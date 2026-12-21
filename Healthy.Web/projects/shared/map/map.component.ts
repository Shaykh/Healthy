import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
  ViewEncapsulation,
} from '@angular/core';

import type { LeafletApi } from './leaflet-loader';
import { LeafletLoader } from './leaflet-loader';
import { MAP_CONFIG } from './map-config';

/** Marqueur de la carte (résultat de recherche, site). */
export interface MapMarker {
  id: string;
  latitude: number;
  longitude: number;
  /** Libellé accessible et infobulle du marqueur (déjà traduit). */
  label: string;
}

/** Position géographique (WGS 84). */
export interface MapPosition {
  latitude: number;
  longitude: number;
}

/** Centre par défaut (Abidjan) tant que rien n'est à montrer. */
const DEFAULT_CENTER: [number, number] = [5.345, -4.025];
const DEFAULT_ZOOM = 11;
const SINGLE_POINT_ZOOM = 15;

/**
 * Carte Leaflet partagée (D12) : marqueurs, position de l'utilisatrice, point choisi par un clic (`pickable`). L'URL des tuiles et
 * l'attribution viennent de `MAP_CONFIG` (configuration d'exécution). Désactivée (`disabled`, mode « données réduites ») :
 * Leaflet n'est pas chargé, aucun élément de carte n'est créé et aucune tuile n'est demandée. Les marqueurs sont des `divIcon`
 * stylés par les rôles de la charte (aucune image ni couleur en dur) ; chaque marqueur est atteignable au clavier.
 */
@Component({
  selector: 'app-ui-map',
  template: `
    @if (!disabled()) {
      <div class="hy-map__canvas" role="application" [attr.aria-label]="ariaLabel()" #canvas></div>
      @if (failed()) {
        <p class="hy-map__error" role="alert">{{ errorLabel() }}</p>
      }
    }
  `,
  styles: `
    app-ui-map {
      display: block;
    }

    .hy-map__canvas {
      width: 100%;
      min-height: 20rem;
      height: 100%;
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-sunken);
    }

    .hy-map__error {
      margin: var(--hy-space-8) 0 0;
      color: var(--hy-color-danger-text);
    }

    .hy-map__marker {
      display: block;
      width: 1.25rem;
      height: 1.25rem;
      border: 2px solid var(--hy-color-surface-default);
      border-radius: var(--hy-radius-full);
      background: var(--hy-color-primary-default);
      box-shadow: 0 0 0 1px var(--hy-color-primary-pressed);
    }

    .hy-map__marker--user {
      background: var(--hy-color-accent-default);
      box-shadow: 0 0 0 1px var(--hy-color-accent-hover);
    }

    .hy-map__marker--picked {
      background: var(--hy-color-danger-solid);
      box-shadow: 0 0 0 1px var(--hy-color-danger-border);
    }
  `,
  encapsulation: ViewEncapsulation.None,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MapComponent {
  private readonly loader = inject(LeafletLoader);
  private readonly config = inject(MAP_CONFIG);
  private readonly canvas = viewChild<ElementRef<HTMLElement>>('canvas');

  /** Marqueurs à dessiner (ceux sans position sont écartés par l'appelant). */
  readonly markers = input<MapMarker[]>([]);
  /** Position de l'utilisatrice, si elle l'a autorisée. */
  readonly userPosition = input<MapPosition | null>(null);
  /** Point choisi (position d'un site) ; marqué et utilisé pour centrer la carte. */
  readonly selected = input<MapPosition | null>(null);
  /** Mode « données réduites » : aucune carte, aucune tuile. */
  readonly disabled = input(false);
  /** Un clic sur la carte choisit une position (portail pro). */
  readonly pickable = input(false);
  /** Nom accessible de la carte (traduit). */
  readonly ariaLabel = input('');
  /** Message affiché si Leaflet ou les tuiles ne peuvent pas être chargés (traduit). */
  readonly errorLabel = input('');
  /** Identifiant du marqueur touché. */
  readonly markerSelect = output<string>();
  /** Position choisie par un clic (carte `pickable`). */
  readonly pick = output<MapPosition>();

  protected readonly failed = signal(false);

  private leaflet: LeafletApi | null = null;
  private map: ReturnType<LeafletApi['map']> | null = null;
  private group: ReturnType<LeafletApi['layerGroup']> | null = null;
  private starting: HTMLElement | null = null;
  private destroyed = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      this.teardown();
    });
    // Création et destruction de la carte selon le mode et la présence du conteneur.
    effect(() => {
      const element = this.canvas()?.nativeElement ?? null;
      const disabled = this.disabled();
      untracked(() => {
        if (disabled || element === null) {
          this.teardown();
        } else if (this.starting !== element) {
          void this.start(element);
        }
      });
    });
    // Redessin à chaque changement de données.
    effect(() => {
      this.markers();
      this.userPosition();
      this.selected();
      untracked(() => this.draw());
    });
  }

  private async start(element: HTMLElement): Promise<void> {
    this.teardown();
    this.starting = element;
    this.failed.set(false);
    try {
      const leaflet = this.leaflet ?? (await this.loader.load());
      if (this.destroyed || this.starting !== element) {
        return;
      }
      this.leaflet = leaflet;
      const map = leaflet.map(element);
      map.setView(DEFAULT_CENTER, DEFAULT_ZOOM);
      leaflet.tileLayer(this.config.tileUrl, { attribution: this.config.attribution, maxZoom: 19 }).addTo(map);
      if (this.pickable()) {
        map.on('click', (event) => this.pick.emit({ latitude: event.latlng.lat, longitude: event.latlng.lng }));
      }
      this.map = map;
      this.group = leaflet.layerGroup().addTo(map) as ReturnType<LeafletApi['layerGroup']>;
      this.draw();
    } catch {
      if (this.starting === element) {
        this.failed.set(true);
      }
    }
  }

  private teardown(): void {
    this.starting = null;
    this.map?.remove();
    this.map = null;
    this.group = null;
  }

  private draw(): void {
    const leaflet = this.leaflet;
    const map = this.map;
    const group = this.group;
    if (!leaflet || !map || !group) {
      return;
    }
    group.clearLayers();
    const points: [number, number][] = [];
    const add = (latitude: number, longitude: number, className: string, title: string, onClick?: () => void): void => {
      const icon = leaflet.divIcon({
        className: '',
        html: `<span class="hy-map__marker ${className}"></span>`,
        iconSize: [20, 20],
        iconAnchor: [10, 10],
      });
      const marker = leaflet.marker([latitude, longitude], { icon, title, alt: title, keyboard: true });
      if (onClick) {
        marker.on('click', onClick);
      }
      group.addLayer(marker);
      points.push([latitude, longitude]);
    };
    for (const m of this.markers()) {
      add(m.latitude, m.longitude, '', m.label, () => this.markerSelect.emit(m.id));
    }
    const user = this.userPosition();
    if (user) {
      add(user.latitude, user.longitude, 'hy-map__marker--user', '');
    }
    const selected = this.selected();
    if (selected) {
      add(selected.latitude, selected.longitude, 'hy-map__marker--picked', '');
    }
    if (selected && points.length === 1) {
      map.setView([selected.latitude, selected.longitude], SINGLE_POINT_ZOOM);
    } else if (points.length === 1) {
      map.setView(points[0], SINGLE_POINT_ZOOM);
    } else if (points.length > 1) {
      map.fitBounds(points, { padding: [24, 24], maxZoom: 16 });
    }
  }
}
