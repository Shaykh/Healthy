import type { Severity } from './status-badge.component';

const SEVERITIES: Readonly<Record<string, Severity>> = {
  verified: 'success',
  published: 'success',
  active: 'success',
  pending_verification: 'info',
  pending: 'info',
  invited: 'info',
  draft: 'neutral',
  rejected: 'danger',
  suspended: 'danger',
  revoked: 'neutral',
  expired: 'neutral',
};

/** Sévérité du badge d'un statut métier ; un statut inconnu est `neutral`. */
export function statusSeverity(status: string): Severity {
  return SEVERITIES[status] ?? 'neutral';
}
