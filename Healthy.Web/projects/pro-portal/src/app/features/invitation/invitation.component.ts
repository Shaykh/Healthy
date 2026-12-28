import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { acceptInvitation, Api, getInvitation, Membership } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { ActiveEstablishmentService, EstablishmentNamesService, TokenRefreshService } from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import { NoticeComponent, PageHeaderComponent, SectionCardComponent } from '@healthy/shared/ui';

/**
 * Invitation reçue par e-mail (US-010, D16) : la route est protégée par la garde de connexion, qui renvoie ici après connexion ou
 * inscription. L'acceptation (e-mail du compte = e-mail de l'invitation, sinon `404`) attend le claim `establishments` (D7) puis
 * rend l'établissement disponible dans le sélecteur. Une invitation déjà acceptée (statut `active`, au retour d'une reconnexion par
 * exemple) n'est plus proposée à l'acceptation.
 */
@Component({
  selector: 'hy-invitation',
  imports: [DatePipe, MatButtonModule, RouterLink, TranslocoPipe, NoticeComponent, PageHeaderComponent, SectionCardComponent],
  templateUrl: './invitation.component.html',
  styleUrl: './invitation.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InvitationComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly transloco = inject(TranslocoService);
  private readonly tokens = inject(TokenRefreshService);
  private readonly names = inject(EstablishmentNamesService);
  private readonly active = inject(ActiveEstablishmentService);
  protected readonly auth = inject(AuthService);

  protected readonly invitation = signal<Membership | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly pending = signal(false);
  protected readonly busy = signal(false);
  private token: string | null = null;

  async ngOnInit(): Promise<void> {
    this.token = this.route.snapshot.paramMap.get('token');
    if (!this.token) {
      this.error.set(this.transloco.translate('invitation.invalidLink'));
      return;
    }
    await this.run(async () => this.invitation.set(await this.api.invoke(getInvitation, { token: this.token as string })));
  }

  protected async accept(): Promise<void> {
    // Le bouton n'est affiché qu'avec une invitation chargée, donc un jeton présent.
    const token = this.token as string;
    this.pending.set(false);
    await this.run(async () => {
      const membership = await this.api.invoke(acceptInvitation, { token, 'Idempotency-Key': crypto.randomUUID() });
      const establishmentId = membership.establishmentId;
      // Staff pose le claim `establishments` de façon asynchrone (D7) : attente bornée, message explicite au-delà.
      const ready = await this.tokens.refreshUntil((auth) => auth.establishments().some((m) => m.id === establishmentId));
      if (!ready || !establishmentId) {
        this.pending.set(true);
        return;
      }
      this.active.set(establishmentId);
      await this.names.load();
      await this.router.navigateByUrl('/establishment');
    });
  }

  /** Ouvre l'établissement de l'invitation s'il figure déjà dans le jeton ; sinon l'établissement actif ne change pas. */
  protected selectEstablishment(invitation: Membership): void {
    const id = invitation.establishmentId;
    if (id && this.auth.establishments().some((m) => m.id === id)) {
      this.active.set(id);
    }
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await action();
    } catch (err) {
      this.invitation.set(null);
      this.error.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.busy.set(false);
    }
  }
}
