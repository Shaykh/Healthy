/**
 * Déclaration minimale de l'API de Leaflet 1.9 réellement utilisée par `MapComponent` : le paquet ne porte pas ses types et
 * `@types/leaflet` n'est pas une dépendance du projet (aucune dépendance ajoutée hors décision, D12).
 */
declare module 'leaflet' {
  export type LatLngTuple = [number, number];

  export interface LeafletMouseEvent {
    latlng: { lat: number; lng: number };
  }

  export interface Layer {
    addTo(map: LeafletMap): this;
    remove(): this;
    on(type: string, fn: (event: LeafletMouseEvent) => void): this;
    bindTooltip?(content: string): this;
  }

  export interface LayerGroup extends Layer {
    clearLayers(): this;
    addLayer(layer: Layer): this;
  }

  export interface LeafletMap {
    setView(center: LatLngTuple, zoom: number): this;
    fitBounds(bounds: LatLngTuple[], options?: { padding?: LatLngTuple; maxZoom?: number }): this;
    invalidateSize(): this;
    on(type: string, fn: (event: LeafletMouseEvent) => void): this;
    remove(): this;
  }

  export function map(element: HTMLElement, options?: { zoomControl?: boolean; attributionControl?: boolean }): LeafletMap;
  export function tileLayer(urlTemplate: string, options?: { attribution?: string; maxZoom?: number }): Layer;
  export function layerGroup(): LayerGroup;
  export function marker(latlng: LatLngTuple, options?: { icon?: unknown; title?: string; keyboard?: boolean; alt?: string }): Layer;
  export function divIcon(options: { className?: string; html?: string; iconSize?: [number, number]; iconAnchor?: [number, number] }): unknown;
}
