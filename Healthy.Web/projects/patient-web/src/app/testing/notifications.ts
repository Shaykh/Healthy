import { NotificationMessage, NotificationService } from '@healthy/shared/ui';

/** Faux service de notifications des tests d'écrans : enregistre les messages affichés (notifications flottantes). */
export class FakeNotifications {
  readonly shown: NotificationMessage[] = [];

  add(message: NotificationMessage): void {
    this.shown.push(message);
  }

  /** Résumés des notifications d'une gravité, dans l'ordre. */
  summaries(severity: NotificationMessage['severity']): string[] {
    return this.shown.filter((message) => message.severity === severity).map((message) => message.summary);
  }
}

/** Fournisseur de test : substitue `NotificationService` par un {@link FakeNotifications}. */
export const provideFakeNotifications = (
  fake: FakeNotifications,
): { provide: typeof NotificationService; useValue: FakeNotifications } => ({ provide: NotificationService, useValue: fake });
