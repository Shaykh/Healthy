import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, inject, Injector, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, DirectoryEntry, PagedDirectoryEntries, searchDirectory } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import { MapComponent, MapMarker } from '@healthy/shared/map';
import { FORM_FIELD_DEFAULTS, NoticeComponent } from '@healthy/shared/ui';

import { focusAfterRender } from '../../../core/focus';
import { ReducedData } from '../../../core/reduced-data';
import { DirectoryReferentials } from '../directory-referentials';
import {
  DEFAULT_FILTERS,
  DEFAULT_RADIUS_KM,
  MAX_RADIUS_KM,
  MIN_RADIUS_KM,
  PAGE_SIZE,
  parseFilters,
  SearchFilters,
  toApiParams,
  toQueryParams,
} from '../directory-query';
import { recordLink, ResultCardComponent } from '../result-card/result-card.component';

/** Nombre de raccourcis de spécialités proposés sous le champ de recherche. */
const SHORTCUT_COUNT = 6;

/** Identifiant d'un marqueur : le type et l'identifiant du résultat. */
const markerKey = (entry: Pick<DirectoryEntry, 'kind' | 'id'>): string => `${entry.kind}:${entry.id}`;

/**
 * Recherche de l'annuaire (US-020 à US-022, D5, D10) : champ unique, raccourcis de spécialités, filtres (RG-024), autour de
 * moi avec rayon (RG-022, géolocalisation demandée à l'usage seulement ; refus : choix de la commune), tri (RG-021), liste de
 * cartes paginée par 20 (RG-027) ou carte des résultats de la page (D12). Les filtres vivent dans l'adresse de la page
 * (recherche partageable, bouton Précédent). Mode « données réduites » : champs réduits, liste seule, aucune carte ni tuile.
 */
@Component({
  selector: 'hy-search',
  imports: [RouterLink, MatButtonModule, MatFormFieldModule, MatInputModule, TranslocoPipe, NoticeComponent, MapComponent, ResultCardComponent],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './search.component.html',
  styleUrl: './search.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchComponent {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly transloco = inject(TranslocoService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  protected readonly referentials = inject(DirectoryReferentials);
  protected readonly reduced = inject(ReducedData);

  protected readonly filters = signal<SearchFilters>(DEFAULT_FILTERS);
  protected readonly result = signal<PagedDirectoryEntries | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly positionError = signal<string | null>(null);
  protected readonly locating = signal(false);
  protected readonly previewKey = signal<string | null>(null);

  protected readonly bounds = { min: MIN_RADIUS_KM, max: MAX_RADIUS_KM };
  protected readonly items = computed(() => this.result()?.items ?? []);
  /** Total des résultats : n'est lu que lorsqu'un résultat est affiché. */
  protected readonly total = computed(() => (this.result() as PagedDirectoryEntries).totalCount);
  protected readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / PAGE_SIZE)));
  protected readonly shortcuts = computed(() => this.referentials.specialties().slice(0, SHORTCUT_COUNT));
  protected readonly neighbourhoods = computed(() => this.referentials.neighbourhoodsOf(this.filters().commune));
  protected readonly hasPosition = computed(() => this.filters().lat !== null && this.filters().lon !== null);
  protected readonly showMap = computed(() => this.filters().view === 'map' && !this.reduced.enabled());
  protected readonly widerRadius = computed(() => Math.min(MAX_RADIUS_KM, this.filters().radiusKm * 2));
  protected readonly canWiden = computed(() => this.hasPosition() && this.filters().radiusKm < MAX_RADIUS_KM);
  protected readonly userPosition = computed(() =>
    this.hasPosition() ? { latitude: this.filters().lat as number, longitude: this.filters().lon as number } : null,
  );

  protected readonly markers = computed<MapMarker[]>(() => {
    return this.items().flatMap((entry) =>
      entry.location ? [{ id: markerKey(entry), latitude: entry.location.latitude, longitude: entry.location.longitude, label: entry.displayName as string }] : [],
    );
  });
  protected readonly withoutPosition = computed(() => this.items().length - this.markers().length);
  protected readonly preview = computed<DirectoryEntry | null>(() => {
    const key = this.previewKey();
    return key ? (this.items().find((entry) => markerKey(entry) === key) ?? null) : null;
  });
  protected readonly link = recordLink;

  private requestId = 0;

  constructor() {
    void this.referentials.load();
    this.route.queryParamMap.pipe(takeUntilDestroyed(inject(DestroyRef))).subscribe((params) => {
      const raw: Record<string, string | undefined> = {};
      for (const key of params.keys) {
        raw[key] = params.get(key) as string;
      }
      this.filters.set(parseFilters(raw));
    });
    // Une recherche par changement de filtre ou de mode « données réduites ».
    effect(() => {
      const filters = this.filters();
      const reduced = this.reduced.enabled();
      untracked(() => void this.search(filters, reduced));
    });
  }

  protected retry(): void {
    void this.search(this.filters(), this.reduced.enabled());
  }

  /** Applique un changement de filtre : l'adresse porte le nouvel état et la recherche repart à la page 1. */
  protected apply(change: Partial<SearchFilters>): void {
    const next: SearchFilters = { ...this.filters(), page: 1, ...change };
    void this.router.navigate([], { relativeTo: this.route, queryParams: toQueryParams(next) });
  }

  protected submit(event: Event, query: string): void {
    event.preventDefault();
    this.apply({ q: query.trim() });
  }

  protected selectValue(event: Event): string {
    return (event.target as HTMLSelectElement).value;
  }

  protected onFee(event: Event): void {
    const value = (event.target as HTMLInputElement).value.trim();
    const fee = value === '' ? null : Number(value);
    this.apply({ maxFeeXof: fee !== null && Number.isFinite(fee) && fee >= 0 ? Math.round(fee) : null });
  }

  protected onRadius(event: Event): void {
    const text = (event.target as HTMLInputElement).value.trim();
    const radius = text === '' ? Number.NaN : Number(text);
    const bounded = Number.isFinite(radius) ? Math.min(MAX_RADIUS_KM, Math.max(MIN_RADIUS_KM, Math.round(radius))) : DEFAULT_RADIUS_KM;
    this.apply({ radiusKm: bounded });
  }

  protected onCommune(commune: string): void {
    this.apply({ commune, neighbourhood: '' });
  }

  protected clearFilters(): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: {} });
  }

  protected clearPosition(): void {
    const sort = this.filters().sort === 'distance' ? 'availability' : this.filters().sort;
    this.apply({ lat: null, lon: null, radiusKm: DEFAULT_RADIUS_KM, sort });
  }

  protected go(page: number): void {
    this.apply({ page });
  }

  protected onReduced(event: Event): void {
    this.reduced.set((event.target as HTMLInputElement).checked);
  }

  protected select(key: string): void {
    this.previewKey.set(key);
  }

  /** « Autour de moi » : la position n'est demandée qu'ici, à l'usage ; un refus propose le choix de la commune (US-021 c1). */
  protected locate(): void {
    this.positionError.set(null);
    if (!navigator.geolocation) {
      this.positionError.set(this.transloco.translate('directory.search.positionUnavailable'));
      return;
    }
    this.locating.set(true);
    navigator.geolocation.getCurrentPosition(
      (position) => {
        this.locating.set(false);
        this.apply({ lat: position.coords.latitude, lon: position.coords.longitude, radiusKm: DEFAULT_RADIUS_KM });
      },
      (failure) => {
        this.locating.set(false);
        const denied = (failure as { code?: number }).code === 1;
        this.positionError.set(this.transloco.translate(denied ? 'directory.search.positionDenied' : 'directory.search.positionUnavailable'));
        focusAfterRender(this.injector, this.host, '.search__commune');
      },
      { timeout: 10000 },
    );
  }

  private async search(filters: SearchFilters, reduced: boolean): Promise<void> {
    const id = ++this.requestId;
    this.loading.set(true);
    this.error.set(null);
    this.previewKey.set(null);
    try {
      const page = await this.api.invoke(searchDirectory, toApiParams(filters, reduced));
      if (id === this.requestId) {
        this.result.set(page);
      }
    } catch (err) {
      if (id === this.requestId) {
        this.result.set(null);
        this.error.set(httpErrorDetail(err, this.transloco));
      }
    } finally {
      if (id === this.requestId) {
        this.loading.set(false);
      }
    }
  }
}
