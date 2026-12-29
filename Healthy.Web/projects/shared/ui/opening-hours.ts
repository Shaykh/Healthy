const WEEKDAYS = ['monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday', 'sunday'];
/** Un lundi quelconque, pour nommer les jours. */
const A_MONDAY = Date.UTC(2024, 0, 1);
const DAY_MS = 86_400_000;

/** Nom d'un jour (0 = lundi) dans la langue demandée, avec une majuscule. */
function dayName(index: number, lang: string): string {
  const name = new Intl.DateTimeFormat(lang, { weekday: 'long', timeZone: 'UTC' }).format(A_MONDAY + index * DAY_MS);
  return name.charAt(0).toUpperCase() + name.slice(1);
}

/** Plages d'une entrée : un texte ou une liste de textes ; toute autre valeur est ignorée. */
function ranges(value: unknown): string {
  return (Array.isArray(value) ? value : [value])
    .filter((item): item is string => typeof item === 'string' && item.trim() !== '')
    .map((item) => item.trim().replace(/(\d{2}:\d{2})\s*-\s*(\d{2}:\d{2})/g, '$1 – $2'))
    .join(', ');
}

/**
 * Horaires d'un site (objet libre du contrat), une ligne par entrée : le texte saisi (`text`) seul, sinon les jours
 * (`monday` à `sunday`) traduits et rangés du lundi au dimanche, puis les autres clés telles quelles. Vide si rien n'est lisible.
 */
export function openingHoursLines(hours: object | null | undefined, lang: string): string[] {
  const entries = { ...hours } as Record<string, unknown>;
  if (typeof entries['text'] === 'string') {
    const text = entries['text'].trim();
    return text ? [text] : [];
  }
  const days = WEEKDAYS.map((key, index) => ({ label: dayName(index, lang), text: ranges(entries[key]) }));
  const others = Object.keys(entries)
    .filter((key) => !WEEKDAYS.includes(key))
    .map((key) => ({ label: key, text: ranges(entries[key]) }));
  return [...days, ...others].filter((line) => line.text).map((line) => `${line.label} : ${line.text}`);
}
