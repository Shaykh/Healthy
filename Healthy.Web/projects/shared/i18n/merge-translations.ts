import type { Translation } from '@jsverse/transloco';

const isObject = (value: unknown): value is Translation =>
  typeof value === 'object' && value !== null && !Array.isArray(value);

/**
 * Fusionne en profondeur deux dictionnaires de traduction : les sous-arbres communs sont fusionnés clé par clé,
 * et pour une même clé feuille la valeur de `override` (l'application) l'emporte sur celle de `base` (`shared`).
 * Aucun des deux arguments n'est modifié.
 */
export function mergeTranslations(base: Translation, override: Translation): Translation {
  const result: Translation = { ...base };
  for (const [key, value] of Object.entries(override)) {
    const existing = result[key];
    result[key] = isObject(existing) && isObject(value) ? mergeTranslations(existing, value) : value;
  }
  return result;
}
