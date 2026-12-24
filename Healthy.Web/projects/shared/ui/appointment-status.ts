import type { Severity } from './status-badge.component';

/** Icône (Material) et sévérité de la charte d'un statut de rendez-vous ; le mot est `ui.appointmentStatus.<statut>`. */
export interface AppointmentStatusPresentation {
  icon: string;
  severity: Severity;
}

const PRESENTATION: Readonly<Record<string, AppointmentStatusPresentation>> = {
  pending_payment: { icon: 'hourglass_empty', severity: 'warning' },
  pending: { icon: 'schedule', severity: 'warning' },
  confirmed: { icon: 'check_circle', severity: 'success' },
  arrived: { icon: 'how_to_reg', severity: 'info' },
  in_consultation: { icon: 'medical_services', severity: 'info' },
  completed: { icon: 'task_alt', severity: 'neutral' },
  cancelled: { icon: 'cancel', severity: 'danger' },
  no_show: { icon: 'person_off', severity: 'danger' },
  expired: { icon: 'timer_off', severity: 'neutral' },
};

/** Présentation d'un statut ; un statut inconnu ou absent est neutre. La couleur ne porte jamais seule l'information. */
export function appointmentStatusPresentation(status: string | undefined): AppointmentStatusPresentation {
  return PRESENTATION[status ?? ''] ?? { icon: 'event', severity: 'neutral' };
}
