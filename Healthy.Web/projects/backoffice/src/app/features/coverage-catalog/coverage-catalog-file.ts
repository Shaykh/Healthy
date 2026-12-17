import type { CoverageCatalogImport } from '@healthy/shared/api';

/** Résultat de la lecture d'un fichier de catalogue CMU : le catalogue et ses effectifs, ou la clé du message d'erreur. */
export type ParsedCatalog =
  | { ok: true; catalog: CoverageCatalogImport; serviceCount: number; establishmentCount: number }
  | { ok: false; errorKey: string };

const isRecord = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null && !Array.isArray(value);

const isService = (value: unknown): boolean =>
  isRecord(value) &&
  typeof value['code'] === 'string' &&
  typeof value['label'] === 'string' &&
  typeof value['patientShareRate'] === 'number';

/**
 * Lit le texte d'un fichier JSON de catalogue et vérifie sa **forme** seulement (aperçu avant envoi) ; les règles de contenu (date non future, parts de 0 à 1,
 * codes uniques…) sont celles du serveur, qui répond `compliance.invalid_coverage_catalog`.
 */
export function parseCatalogFile(text: string): ParsedCatalog {
  let json: unknown;
  try {
    json = JSON.parse(text);
  } catch {
    return { ok: false, errorKey: 'coverageCatalog.errors.notJson' };
  }
  if (
    !isRecord(json) ||
    typeof json['source'] !== 'string' ||
    typeof json['referenceDate'] !== 'string' ||
    !Array.isArray(json['coveredServices']) ||
    !json['coveredServices'].every(isService) ||
    !Array.isArray(json['conventionedEstablishmentIds']) ||
    !json['conventionedEstablishmentIds'].every((id) => typeof id === 'string')
  ) {
    return { ok: false, errorKey: 'coverageCatalog.errors.invalidShape' };
  }
  const catalog = json as unknown as CoverageCatalogImport;
  return { ok: true, catalog, serviceCount: catalog.coveredServices.length, establishmentCount: catalog.conventionedEstablishmentIds.length };
}
