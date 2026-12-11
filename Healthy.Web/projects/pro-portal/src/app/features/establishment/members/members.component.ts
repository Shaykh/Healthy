import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, effect, ElementRef, inject, Injector, signal, untracked } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatTableModule } from '@angular/material/table';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, inviteMember, listMembers, Membership, MembershipInput, revokeMembership } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  EmptyStateComponent,
  FORM_FIELD_DEFAULTS,
  NoticeComponent,
  PageHeaderComponent,
  SectionCardComponent,
  StatusBadgeComponent,
  statusSeverity,
} from '@healthy/shared/ui';
import { ActionFeedback } from '../../../core/action-feedback';
import { focusAfterRender } from '../../../core/focus';

/** Rôles d'appartenance du contrat (`MembershipInput.roles`). */
export const MEMBER_ROLES: readonly MembershipInput['roles'][number][] = [
  'practitioner',
  'replacement',
  'secretary',
  'reception',
  'establishment_billing',
  'establishment_admin',
];

/** Membres et invitations d'un établissement (US-010) ; écran réservé à l'`establishment_admin` (garde de route, D16). */
@Component({
  selector: 'hy-members',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatTableModule,
    TranslocoPipe,
    EmptyStateComponent,
    NoticeComponent,
    PageHeaderComponent,
    SectionCardComponent,
    StatusBadgeComponent,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './members.component.html',
  styleUrl: './members.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MembersComponent {
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly active = inject(ActiveEstablishmentService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  protected readonly roles = MEMBER_ROLES;
  protected readonly columns = ['email', 'roles', 'status', 'actions'];
  /** Sévérité du badge d'un statut (règle 4 de la présentation des écrans). */
  protected readonly severity = statusSeverity;
  protected readonly members = signal<Membership[]>([]);
  protected readonly selectedRoles = signal<MembershipInput['roles']>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly invitedEmail = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);
  /** Formulaire d'invitation affiché à la demande (bouton « Inviter un membre »), sous la liste des membres. */
  protected readonly inviteFormOpen = signal(false);

  protected readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(255)]],
  });

  constructor() {
    effect(() => {
      const id = this.active.establishmentId();
      untracked(() => void this.reload(id));
    });
  }

  protected openInviteForm(): void {
    this.invitedEmail.set(null);
    this.inviteFormOpen.set(true);
    focusAfterRender(this.injector, this.host, '.members__invite input');
  }

  /** Referme le formulaire, efface la saisie (e-mail et rôles) et rend le focus au bouton d'ouverture. */
  protected closeInviteForm(): void {
    this.resetInviteForm();
    focusAfterRender(this.injector, this.host, '.members__open-invite');
  }

  protected toggleRole(role: MembershipInput['roles'][number], checked: boolean): void {
    this.selectedRoles.update((current) => (checked ? [...current, role] : current.filter((r) => r !== role)));
  }

  protected async invite(): Promise<void> {
    const id = this.active.establishmentId();
    this.submitted.set(true);
    if (!id || this.form.invalid || this.selectedRoles().length === 0) {
      this.form.markAllAsTouched();
      return;
    }
    const email = this.form.getRawValue().email.trim();
    await this.run(async () => {
      await this.api.invoke(inviteMember, {
        'X-Establishment-Id': id,
        'Idempotency-Key': crypto.randomUUID(),
        body: { professionalEmail: email, roles: this.selectedRoles() },
      });
      this.invitedEmail.set(email);
      this.feedback.success('members.invited', { email });
      this.resetInviteForm();
      await this.fetch(id);
    });
  }

  protected async revoke(member: Membership): Promise<void> {
    // La liste n'est affichée que pour l'établissement actif chargé : l'identifiant et celui du membre existent.
    const id = this.active.establishmentId() as string;
    const membershipId = member.id as string;
    await this.run(async () => {
      await this.api.invoke(revokeMembership, { membershipId, 'X-Establishment-Id': id });
      this.feedback.success('members.revoked');
      await this.fetch(id);
    });
  }

  private resetInviteForm(): void {
    this.form.reset();
    this.selectedRoles.set([]);
    this.submitted.set(false);
    this.inviteFormOpen.set(false);
  }

  private async reload(id: string | null): Promise<void> {
    if (id === null) {
      this.members.set([]);
      return;
    }
    await this.run(() => this.fetch(id));
  }

  private async fetch(id: string): Promise<void> {
    this.members.set(await this.api.invoke(listMembers, { 'X-Establishment-Id': id }));
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await action();
    } catch (err) {
      // Message en haut de l'écran et notification flottante, visible même en bas d'une page longue.
      const message = httpErrorDetail(err, this.transloco);
      this.error.set(message);
      this.feedback.error(message);
    } finally {
      this.busy.set(false);
    }
  }
}
