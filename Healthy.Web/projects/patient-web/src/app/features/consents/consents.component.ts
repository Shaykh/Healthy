import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, Consent, ConsentRequirement, Consents, getConsentRequirements, grantConsent, listMyConsents, listMyDependents, PatientProfile, revokeConsent } from '@healthy/shared/api';
import { ConfirmService, EmptyStateComponent, NoticeComponent, PageHeaderComponent, SectionCardComponent, StatusBadgeComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../core/action-feedback';
import { ActionRunner, ActionState } from '../../core/action-runner';
import { PatientSession } from '../../core/patient-session';
import { orEmpty } from '../../core/text';

/** Personne dont les consentements sont affichés : soi-même ou un proche. */
interface Person {
  id: string;
  label: string;
  /** Seul le patient lui-même et le représentant légal accordent et retirent ; un aidant lit (US-004 c3). */
  canEdit: boolean;
}

/** Ligne d'un consentement en vigueur (type d'inscription) : consentement actif, ou dernier retrait, ou rien. */
interface CurrentConsent {
  kind: NonNullable<ConsentRequirement['kind']>;
  version: string;
  /** Texte en vigueur ; absent : ni lecture ni acceptation possibles. */
  text: string | null;
  active: Consent | null;
  lastRevoked: Consent | null;
}

/**
 * Consentements (US-005, RG-009) : sélection de la personne (soi ou un proche), consentements en vigueur avec retrait
 * (confirmation) et rétablissement (nouveau consentement, l'historique est conservé), historique avec date et version. Pour un
 * aidant, l'écran est en lecture seule : aucun bouton de retrait ni de rétablissement, mais le texte en vigueur reste lisible.
 * Accorder et rétablir affichent d'abord le texte en vigueur : l'appel n'a lieu qu'après « J'ai lu et j'accepte » (consentement éclairé).
 */
@Component({
  selector: 'hy-consents',
  imports: [DatePipe, MatButtonModule, TranslocoPipe, EmptyStateComponent, NoticeComponent, PageHeaderComponent, SectionCardComponent, StatusBadgeComponent],
  templateUrl: './consents.component.html',
  styleUrl: './consents.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConsentsComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly runner = inject(ActionRunner);
  private readonly feedback = inject(ActionFeedback);
  private readonly confirm = inject(ConfirmService);
  private readonly session = inject(PatientSession);

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly state: ActionState = { busy: this.busy, error: this.error };
  private readonly dependents = signal<PatientProfile[]>([]);
  private readonly requirements = signal<ConsentRequirement[]>([]);
  private readonly consents = signal<Consents | null>(null);
  protected readonly loaded = signal(false);
  protected readonly selectedId = signal('');
  /** Texte déplié : consentement concerné et mode (lecture seule ou acceptation avant enregistrement). */
  protected readonly viewing = signal<{ kind: string; mode: 'read' | 'accept' } | null>(null);

  /** Soi-même puis les proches. */
  protected readonly people = computed<Person[]>(() => [
    { id: this.ownId(), label: this.transloco.translate('consents.myself'), canEdit: true },
    ...this.dependents().map((dependent) => ({
      id: dependent.id as string,
      label: `${orEmpty(dependent.firstName)} ${orEmpty(dependent.lastName)}`.trim(),
      canEdit: dependent.legalRepresentative === true,
    })),
  ]);
  protected readonly selected = computed(() => this.people().find((person) => person.id === this.selectedId()) as Person);
  protected readonly history = computed(() => this.consents()?.items ?? []);
  /** Consentements d'inscription (textes en vigueur) avec leur état pour la personne choisie. */
  protected readonly current = computed<CurrentConsent[]>(() =>
    this.requirements().map(({ kind, version, text }) => ({
      kind: kind as CurrentConsent['kind'],
      version: version as string,
      text: text ? text : null,
      active: this.history().find((item) => item.kind === kind && !item.revokedAt) ?? null,
      lastRevoked: this.history().find((item) => item.kind === kind && !!item.revokedAt) ?? null,
    })),
  );

  async ngOnInit(): Promise<void> {
    this.selectedId.set(this.ownId());
    await this.runner.run(this.state, async () => {
      const [requirements, dependents] = await Promise.all([this.api.invoke(getConsentRequirements), this.api.invoke(listMyDependents)]);
      this.requirements.set(requirements.items as ConsentRequirement[]);
      this.dependents.set(dependents);
      await this.load();
    });
    this.loaded.set(true);
  }

  protected async select(id: string): Promise<void> {
    this.selectedId.set(id);
    this.viewing.set(null);
    await this.runner.run(this.state, () => this.load());
  }

  /** Retire un consentement après confirmation. */
  protected revoke(consent: Consent, kind: string): void {
    this.confirm.confirm({
      header: this.transloco.translate('consents.revokeConfirmTitle'),
      message: this.transloco.translate('consents.revokeConfirmMessage', { kind: this.transloco.translate(`consents.kinds.${kind}`) }),
      icon: 'warning',
      danger: true,
      accept: () => {
        void this.change(() => this.api.invoke(revokeConsent, { consentId: consent.id as string }).then(() => undefined), 'consents.revoked');
      },
    });
  }

  /** Déplie ou replie le texte en vigueur en lecture seule. */
  protected toggleReading(item: CurrentConsent): void {
    const open = this.viewing()?.kind === item.kind && this.viewing()?.mode === 'read';
    this.viewing.set(open ? null : { kind: item.kind, mode: 'read' });
  }

  /** Affiche le texte en vigueur avant d'accorder ou de rétablir (bouton désactivé sans texte, et acceptation impossible sans texte affiché). */
  protected startGrant(item: CurrentConsent): void {
    this.viewing.set({ kind: item.kind, mode: 'accept' });
  }

  protected closeText(): void {
    this.viewing.set(null);
  }

  /** Accorde (ou rétablit) un consentement pour la version dont le texte vient d'être lu et accepté. */
  protected async grant(item: CurrentConsent): Promise<void> {
    this.viewing.set(null);
    const patientId = this.selectedId() === this.ownId() ? undefined : this.selectedId();
    await this.change(
      () =>
        this.api
          .invoke(grantConsent, { 'Idempotency-Key': crypto.randomUUID(), body: { kind: item.kind, version: item.version, patientId } })
          .then(() => undefined),
      item.lastRevoked ? 'consents.restored' : 'consents.granted',
    );
  }

  private async change(action: () => Promise<void>, successKey: string): Promise<void> {
    const done = await this.runner.run(this.state, async () => {
      await action();
      await this.load();
    });
    if (done) {
      this.feedback.success(successKey);
    }
  }

  private ownId(): string {
    return this.session.profile()?.id as string;
  }

  /** Lit les consentements de la personne choisie ; ceux du patient lui-même mettent aussi à jour l'état d'inscription. */
  private async load(): Promise<void> {
    const own = this.selectedId() === this.ownId();
    this.consents.set(await this.api.invoke(listMyConsents, own ? {} : { patientId: this.selectedId() }));
    if (own) {
      await this.session.refresh();
    }
  }
}
