/** Fuseau d'affichage de toutes les heures de l'agenda et des créneaux (RG-048). */
export const AGENDA_TIME_ZONE = 'Africa/Abidjan';

/** Clé d'un jour civil, `AAAA-MM-JJ`, dans le fuseau d'Abidjan. */
export type DayKey = string;

const dayFormat = new Intl.DateTimeFormat('en-CA', { timeZone: AGENDA_TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' });

/** Jour civil (fuseau d'Abidjan) d'un instant ISO 8601. */
export function abidjanDayKey(iso: string): DayKey {
  return dayFormat.format(new Date(iso));
}

/** Heure `HH:mm` (24 h, fuseau d'Abidjan) d'un instant ISO 8601, dans la langue demandée. */
export function abidjanTime(iso: string, lang: string): string {
  return new Intl.DateTimeFormat(lang, { timeZone: AGENDA_TIME_ZONE, hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date(iso));
}

/** Ajoute `count` jours (négatif accepté) à un jour civil. */
export function addDays(day: DayKey, count: number): DayKey {
  const date = new Date(`${day}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + count);
  return date.toISOString().slice(0, 10);
}

/**
 * Début d'un jour civil en instant ISO 8601. Africa/Abidjan est à UTC+0 sans changement d'heure : minuit local est minuit UTC.
 */
export function dayStartIso(day: DayKey): string {
  return new Date(`${day}T00:00:00Z`).toISOString();
}

/** Libellé court d'un jour (« mer. 23 déc. »), dans la langue demandée. */
export function abidjanDayLabel(day: DayKey, lang: string): string {
  return new Intl.DateTimeFormat(lang, { timeZone: 'UTC', weekday: 'short', day: 'numeric', month: 'short' }).format(new Date(`${day}T00:00:00Z`));
}

/** Date complète d'un instant ISO 8601 (« mercredi 30 décembre 2026 »), en jour d'Abidjan et dans la langue demandée. */
export function abidjanDateLong(iso: string, lang: string): string {
  return new Intl.DateTimeFormat(lang, { timeZone: AGENDA_TIME_ZONE, weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }).format(new Date(iso));
}
