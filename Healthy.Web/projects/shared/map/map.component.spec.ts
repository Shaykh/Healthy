import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { LeafletLoader } from './leaflet-loader';
import { MAP_CONFIG } from './map-config';
import { MapComponent, MapMarker, MapPosition } from './map.component';

type Handler = (event: { latlng: { lat: number; lng: number } }) => void;

/** Faux Leaflet : enregistre les couches créées et permet de simuler un clic. */
class FakeLeaflet {
  tileLayers: { url: string; options: { attribution?: string } }[] = [];
  markers: { latlng: [number, number]; options: { title?: string; icon?: unknown }; handlers: Record<string, Handler> }[] = [];
  mapHandlers: Record<string, Handler> = {};
  maps = 0;
  removed = 0;
  fitted: unknown[] = [];
  views: unknown[] = [];

  map = () => {
    this.maps++;
    const map = {
      setView: (center: unknown, zoom: unknown) => { this.views.push([center, zoom]); return map; },
      fitBounds: (bounds: unknown) => { this.fitted.push(bounds); return map; },
      invalidateSize: () => map,
      on: (type: string, fn: Handler) => { this.mapHandlers[type] = fn; return map; },
      remove: () => { this.removed++; return map; },
    };
    return map;
  };
  tileLayer = (url: string, options: { attribution?: string }) => {
    this.tileLayers.push({ url, options });
    return { addTo: () => ({}) };
  };
  layerGroup = () => {
    const group = {
      layers: [] as unknown[],
      addTo: () => group,
      clearLayers: () => { this.markers.length = 0; return group; },
      addLayer: (layer: unknown) => { group.layers.push(layer); return group; },
      remove: () => group,
      on: () => group,
    };
    return group;
  };
  marker = (latlng: [number, number], options: { title?: string; icon?: unknown }) => {
    const entry = { latlng, options, handlers: {} as Record<string, Handler> };
    this.markers.push(entry);
    const layer = { addTo: () => layer, remove: () => layer, on: (type: string, fn: Handler) => { entry.handlers[type] = fn; return layer; } };
    return layer;
  };
  divIcon = (options: unknown) => options;
}

@Component({
  imports: [MapComponent],
  template: `<app-ui-map
    [markers]="markers()"
    [userPosition]="user()"
    [selected]="selected()"
    [disabled]="disabled()"
    [pickable]="pickable()"
    ariaLabel="Map"
    (markerSelect)="selectedId = $event"
    (pick)="picked = $event"
  />`,
})
class HostComponent {
  markers = signal<MapMarker[]>([]);
  user = signal<MapPosition | null>(null);
  selected = signal<MapPosition | null>(null);
  disabled = signal(false);
  pickable = signal(false);
  selectedId: string | null = null;
  picked: MapPosition | null = null;
}

describe('MapComponent', () => {
  let leaflet: FakeLeaflet;
  let loads: number;
  let fixture: ComponentFixture<HostComponent>;

  const settle = async (): Promise<void> => {
    for (let i = 0; i < 4; i++) {
      await fixture.whenStable();
      fixture.detectChanges();
      await new Promise((resolve) => setTimeout(resolve, 0));
    }
  };

  const create = async (setup?: (host: HostComponent) => void): Promise<HostComponent> => {
    fixture = TestBed.createComponent(HostComponent);
    setup?.(fixture.componentInstance);
    fixture.detectChanges();
    await settle();
    return fixture.componentInstance;
  };

  beforeEach(() => {
    leaflet = new FakeLeaflet();
    loads = 0;
    TestBed.configureTestingModule({
      providers: [
        { provide: LeafletLoader, useValue: { load: () => { loads++; return Promise.resolve(leaflet); } } },
        { provide: MAP_CONFIG, useValue: { tileUrl: 'https://tiles.test/{z}/{x}/{y}.png', attribution: 'Tiles test' } },
      ],
    });
  });

  it('Given_AnEnabledMap_When_Displayed_Then_TheConfiguredTilesAndAttributionAreUsed', async () => {
    await create();

    expect(loads).toBe(1);
    expect(leaflet.tileLayers).toEqual([{ url: 'https://tiles.test/{z}/{x}/{y}.png', options: expect.objectContaining({ attribution: 'Tiles test' }) }]);
  });

  it('Given_ReducedData_When_Displayed_Then_LeafletIsNeverLoadedAndNoTileIsRequested', async () => {
    await create((host) => host.disabled.set(true));

    expect(loads).toBe(0);
    expect(leaflet.maps).toBe(0);
    expect(leaflet.tileLayers).toHaveLength(0);
    expect(fixture.nativeElement.querySelector('.hy-map__canvas')).toBeNull();
  });

  it('Given_AMapShown_When_ReducedDataIsTurnedOn_Then_TheMapIsDestroyed', async () => {
    const host = await create();
    expect(leaflet.maps).toBe(1);

    host.disabled.set(true);
    await settle();

    expect(leaflet.removed).toBe(1);
    expect(fixture.nativeElement.querySelector('.hy-map__canvas')).toBeNull();
  });

  it('Given_Markers_When_Displayed_Then_OneMarkerPerResultIsDrawnAndTheMapFitsThem', async () => {
    await create((host) =>
      host.markers.set([
        { id: 'a', latitude: 5.3, longitude: -4.0, label: 'Dr A' },
        { id: 'b', latitude: 5.4, longitude: -4.1, label: 'Dr B' },
      ]),
    );

    expect(leaflet.markers.map((m) => m.latlng)).toEqual([[5.3, -4.0], [5.4, -4.1]]);
    expect(leaflet.markers.map((m) => m.options.title)).toEqual(['Dr A', 'Dr B']);
    expect(leaflet.fitted).toHaveLength(1);
  });

  it('Given_AMarker_When_Clicked_Then_ItsIdIsEmitted', async () => {
    const host = await create((h) => h.markers.set([{ id: 'a', latitude: 5.3, longitude: -4.0, label: 'Dr A' }]));

    leaflet.markers[0].handlers['click']({ latlng: { lat: 5.3, lng: -4.0 } });

    expect(host.selectedId).toBe('a');
  });

  it('Given_TheUserPosition_When_Displayed_Then_ItIsDrawnWithADistinctMarker', async () => {
    await create((host) => host.user.set({ latitude: 5.35, longitude: -4.05 }));

    expect(leaflet.markers).toHaveLength(1);
    expect(leaflet.markers[0].latlng).toEqual([5.35, -4.05]);
    expect(JSON.stringify(leaflet.markers[0].options.icon)).toContain('hy-map__marker--user');
  });

  it('Given_APickableMap_When_Clicked_Then_ThePositionIsEmittedAndMarked', async () => {
    const host = await create((h) => h.pickable.set(true));

    leaflet.mapHandlers['click']({ latlng: { lat: 5.31, lng: -4.02 } });

    expect(host.picked).toEqual({ latitude: 5.31, longitude: -4.02 });
  });

  it('Given_ANonPickableMap_When_Created_Then_NoClickHandlerIsRegistered', async () => {
    await create();

    expect(leaflet.mapHandlers['click']).toBeUndefined();
  });

  it('Given_ASelectedPosition_When_Displayed_Then_ItIsMarkedAndTheMapIsCenteredOnIt', async () => {
    await create((host) => host.selected.set({ latitude: 5.33, longitude: -4.03 }));

    expect(leaflet.markers.map((m) => m.latlng)).toContainEqual([5.33, -4.03]);
    expect(JSON.stringify(leaflet.views)).toContain('5.33');
  });

  it('Given_ALoadFailure_When_Displayed_Then_AnErrorStateIsShownInsteadOfTheMap', async () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [{ provide: LeafletLoader, useValue: { load: () => Promise.reject(new Error('offline')) } }],
    });

    await create();

    expect(fixture.nativeElement.querySelector('.hy-map__error')).not.toBeNull();
  });
});
