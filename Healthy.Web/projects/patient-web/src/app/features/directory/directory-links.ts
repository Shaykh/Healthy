/** Lieu d'un site tel que l'annuaire le publie (position facultative, RG-025). */
export interface SitePlace {
  latitude?: number;
  longitude?: number;
  addressLine?: string;
  landmark?: string;
  name?: string;
}

/** Action d'itinéraire (D11) : ouvrir un lien de cartes, ou, sans position, copier l'adresse et le point de repère. */
export type ItineraryAction = { kind: 'link'; url: string } | { kind: 'copy'; text: string };

/** Lien d'itinéraire en ligne par défaut (OpenStreetMap) ; le fournisseur est configurable à l'exécution (`directionsUrl`). */
export const DEFAULT_DIRECTIONS_URL = 'https://www.openstreetmap.org/directions?to={lat}%2C{lon}';

/**
 * Itinéraire vers un site (US-025) : `geo:` sur mobile (l'application de cartes du téléphone), lien de cartes en ligne sinon ;
 * site sans position : adresse et point de repère à copier.
 */
export function itineraryFor(place: SitePlace, options: { mobile: boolean; directionsUrl: string }): ItineraryAction {
  const { latitude, longitude } = place;
  if (latitude !== undefined && longitude !== undefined) {
    if (options.mobile) {
      const label = place.name ? `(${encodeURIComponent(place.name)})` : '';
      return { kind: 'link', url: `geo:${latitude},${longitude}?q=${latitude},${longitude}${label}` };
    }
    return { kind: 'link', url: options.directionsUrl.replaceAll('{lat}', String(latitude)).replaceAll('{lon}', String(longitude)) };
  }
  return { kind: 'copy', text: [place.addressLine, place.landmark].filter((part): part is string => !!part).join(' - ') };
}

/** Lien de partage d'une fiche : fiche publique du web patient, lisible sans compte (US-026). */
export function shareUrl(baseUrl: string, kind: 'professional' | 'establishment', id: string): string {
  const base = baseUrl.replace(/\/+$/, '');
  return `${base}/directory/${kind === 'professional' ? 'professionals' : 'establishments'}/${id}`;
}

/** Vrai pour un navigateur de téléphone (Android, iPhone) : l'itinéraire passe alors par `geo:`. */
export function isMobileDevice(userAgent: string): boolean {
  return /Android|iPhone|iPad|iPod|Mobile/i.test(userAgent);
}
