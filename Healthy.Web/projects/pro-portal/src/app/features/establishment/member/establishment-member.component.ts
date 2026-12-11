import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';

import { AuthService } from '@healthy/shared/auth';
import { ActiveEstablishmentService, ESTABLISHMENT_PRACTITIONER_ROLE, EstablishmentNamesService } from '@healthy/shared/establishment';
import { NoticeComponent, PageHeaderComponent, SectionCardComponent, StatusBadgeComponent, statusSeverity } from '@healthy/shared/ui';

/**
 * Vue « Mon établissement » d'un membre sans le rôle d'administrateur (RCT-12-15) : nom et statut de l'établissement
 * (`getMyEstablishments`), rôles du jeton, lien « Actes » pour un praticien (POL-141). Les informations, sites et membres sont
 * gérés par les administrateurs : aucune route réservée (POL-111) n'est appelée.
 */
@Component({
  selector: 'hy-establishment-member',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, NoticeComponent, PageHeaderComponent, SectionCardComponent, StatusBadgeComponent],
  templateUrl: './establishment-member.component.html',
  styleUrl: './establishment-member.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EstablishmentMemberComponent {
  private readonly auth = inject(AuthService);
  private readonly active = inject(ActiveEstablishmentService);
  private readonly names = inject(EstablishmentNamesService);

  protected readonly severity = statusSeverity;
  private readonly activeId = computed(() => this.active.establishmentId() as string);
  protected readonly name = computed(() => {
    this.names.summaries();
    return this.names.nameOf(this.activeId());
  });
  protected readonly summary = computed(() => this.names.summaries().find((s) => s.id === this.activeId()));
  protected readonly roles = computed(() => this.auth.establishments().find((m) => m.id === this.activeId())?.roles ?? []);
  protected readonly isPractitioner = computed(() => this.roles().includes(ESTABLISHMENT_PRACTITIONER_ROLE));

  constructor() {
    void this.names.load();
  }
}
