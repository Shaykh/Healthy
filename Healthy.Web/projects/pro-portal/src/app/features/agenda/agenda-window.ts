import { addDays, DayKey } from '@healthy/shared/ui';

/** Vue de l'agenda : jour, semaine (du lundi) ou mois (grille de 6 semaines, 42 jours, borne du contrat `getAgenda`). */
export type AgendaView = 'day' | 'week' | 'month';

const toDate = (day: DayKey): Date => new Date(`${day}T00:00:00Z`);

/** Lundi de la semaine du jour donné (la semaine commence le lundi : `weekday` 1 à 7 du contrat). */
export function mondayOf(day: DayKey): DayKey {
  const weekday = toDate(day).getUTCDay();
  return addDays(day, -((weekday + 6) % 7));
}

/** Premier jour et nombre de jours à demander à `getAgenda` pour la vue et le jour d'ancrage (jamais plus de 42 jours). */
export function agendaWindow(view: AgendaView, anchor: DayKey): { from: DayKey; days: number } {
  switch (view) {
    case 'day':
      return { from: anchor, days: 1 };
    case 'week':
      return { from: mondayOf(anchor), days: 7 };
    case 'month':
      return { from: mondayOf(`${anchor.slice(0, 7)}-01`), days: 42 };
  }
}

/** Déplace le jour d'ancrage d'un pas de la vue (±1 jour, ±7 jours, ±1 mois en conservant le jour, borné au dernier jour du mois). */
export function shiftAnchor(view: AgendaView, anchor: DayKey, step: 1 | -1): DayKey {
  if (view === 'day') {
    return addDays(anchor, step);
  }
  if (view === 'week') {
    return addDays(anchor, 7 * step);
  }
  const date = toDate(anchor);
  const dayOfMonth = date.getUTCDate();
  date.setUTCDate(1);
  date.setUTCMonth(date.getUTCMonth() + step);
  const lastDay = new Date(Date.UTC(date.getUTCFullYear(), date.getUTCMonth() + 1, 0)).getUTCDate();
  date.setUTCDate(Math.min(dayOfMonth, lastDay));
  return date.toISOString().slice(0, 10);
}
