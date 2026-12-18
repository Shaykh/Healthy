import { SearchDirectory$Params } from '@healthy/shared/api';

/** Filtres de la recherche, portés par l'adresse de la page (partageable, bouton Précédent). */
export interface SearchFilters {
  q: string;
  specialty: string;
  commune: string;
  neighbourhood: string;
  lat: number | null;
  lon: number | null;
  radiusKm: number;
  maxFeeXof: number | null;
  acceptsCmu: boolean;
  gender: '' | 'female' | 'male';
  mode: '' | 'in_person' | 'teleconsultation' | 'home_visit';
  sort: 'availability' | 'distance' | 'fee';
  page: number;
  view: 'list' | 'map';
}

export const PAGE_SIZE = 20;
export const DEFAULT_RADIUS_KM = 5;
export const MIN_RADIUS_KM = 1;
export const MAX_RADIUS_KM = 50;

/** Champs demandés en mode « données réduites » (RG-027) : ni point de repère, ni modes, ni disponibilité. */
const REDUCED_FIELDS = 'displayName,specialties,commune,neighbourhood,distanceMeters,feeMinXof,verified,acceptsCmu,siteId';

export const DEFAULT_FILTERS: SearchFilters = {
  q: '',
  specialty: '',
  commune: '',
  neighbourhood: '',
  lat: null,
  lon: null,
  radiusKm: DEFAULT_RADIUS_KM,
  maxFeeXof: null,
  acceptsCmu: false,
  gender: '',
  mode: '',
  sort: 'availability',
  page: 1,
  view: 'list',
};

type Raw = Record<string, string | undefined>;

const number = (value: string | undefined): number | null => {
  if (value === undefined || value.trim() === '') {
    return null;
  }
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : null;
};

const oneOf = <T extends string>(value: string | undefined, allowed: readonly T[], fallback: T): T =>
  allowed.includes(value as T) ? (value as T) : fallback;

/** Lit les filtres de l'adresse ; toute valeur invalide retombe sur le défaut du contrat (rayon borné de 1 à 50 km, RG-022). */
export function parseFilters(params: Raw): SearchFilters {
  const lat = number(params['lat']);
  const lon = number(params['lon']);
  const hasPosition = lat !== null && lon !== null;
  const radius = number(params['radiusKm']);
  const fee = number(params['maxFeeXof']);
  const page = number(params['page']);
  return {
    q: params['q'] ?? '',
    specialty: params['specialty'] ?? '',
    commune: params['commune'] ?? '',
    neighbourhood: params['neighbourhood'] ?? '',
    lat: hasPosition ? lat : null,
    lon: hasPosition ? lon : null,
    radiusKm: radius === null ? DEFAULT_RADIUS_KM : Math.min(MAX_RADIUS_KM, Math.max(MIN_RADIUS_KM, Math.round(radius))),
    maxFeeXof: fee !== null && fee >= 0 ? Math.round(fee) : null,
    acceptsCmu: params['acceptsCmu'] === 'true',
    gender: oneOf(params['gender'], ['', 'female', 'male'], ''),
    mode: oneOf(params['mode'], ['', 'in_person', 'teleconsultation', 'home_visit'], ''),
    sort: oneOf(params['sort'], ['availability', 'distance', 'fee'], 'availability'),
    page: page !== null && page >= 1 ? Math.floor(page) : 1,
    view: oneOf(params['view'], ['list', 'map'], 'list'),
  };
}

/** Adresse de la page : seules les valeurs différentes du défaut sont écrites. */
export function toQueryParams(filters: SearchFilters): Record<string, string> {
  const query: Record<string, string> = {};
  const set = (key: string, value: string, defaultValue: string): void => {
    if (value !== defaultValue) {
      query[key] = value;
    }
  };
  set('q', filters.q, '');
  set('specialty', filters.specialty, '');
  set('commune', filters.commune, '');
  set('neighbourhood', filters.neighbourhood, '');
  if (filters.lat !== null && filters.lon !== null) {
    query['lat'] = String(filters.lat);
    query['lon'] = String(filters.lon);
    set('radiusKm', String(filters.radiusKm), String(DEFAULT_RADIUS_KM));
  }
  if (filters.maxFeeXof !== null) {
    query['maxFeeXof'] = String(filters.maxFeeXof);
  }
  if (filters.acceptsCmu) {
    query['acceptsCmu'] = 'true';
  }
  set('gender', filters.gender, '');
  set('mode', filters.mode, '');
  set('sort', filters.sort, 'availability');
  set('page', String(filters.page), '1');
  set('view', filters.view, 'list');
  return query;
}

/** Paramètres de `searchDirectory` : rayon seulement avec une position, tri par distance seulement avec une position. */
export function toApiParams(filters: SearchFilters, reduced: boolean): SearchDirectory$Params {
  const hasPosition = filters.lat !== null && filters.lon !== null;
  const params: SearchDirectory$Params = {
    page: filters.page,
    pageSize: PAGE_SIZE,
    sort: filters.sort === 'distance' && !hasPosition ? 'availability' : filters.sort,
  };
  const q = filters.q.trim();
  if (q) {
    params.q = q;
  }
  if (filters.specialty) {
    params.specialty = filters.specialty;
  }
  if (filters.commune) {
    params.commune = filters.commune;
  }
  if (filters.neighbourhood) {
    params.neighbourhood = filters.neighbourhood;
  }
  if (hasPosition) {
    params.lat = filters.lat as number;
    params.lon = filters.lon as number;
    params.radiusKm = filters.radiusKm;
  }
  if (filters.maxFeeXof !== null) {
    params.maxFeeXof = filters.maxFeeXof;
  }
  if (filters.acceptsCmu) {
    params.acceptsCmu = true;
  }
  if (filters.gender) {
    params.gender = filters.gender;
  }
  if (filters.mode) {
    params.mode = filters.mode;
  }
  if (reduced) {
    params.fields = REDUCED_FIELDS;
  }
  return params;
}
