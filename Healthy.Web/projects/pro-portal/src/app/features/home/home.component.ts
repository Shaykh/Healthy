import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, Injector, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { TranslocoPipe } from '@jsverse/transloco';

import { Api, getMyProfessionalProfile } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { ActiveEstablishmentService, EstablishmentNamesService } from '@healthy/shared/establishment';
import { PageHeaderComponent, StatusBadgeComponent, statusSeverity } from '@healthy/shared/ui';

import { isNonClinicalOnly } from '../../core/non-clinical';

/** État de la lecture du profil : en cours, trouvé, absent (404, à créer) ou en erreur (absorbée). */
type ProfileState = 'loading' | 'found' | 'missing' | 'error';

/**
 * Accueil du portail professionnel, en tableau de bord (RCT-12-16) : tuiles « Mon profil » (statut de vérification) et
 * « Mon établissement » (nom et statut de l'établissement actif), chacune avec un accès direct. Lectures déjà utilisées
 * par le portail (`getMyProfessionalProfile`, `getMyEstablishments`) ; une erreur de chargement est absorbée : la tuile
 * n'affiche alors pas de statut mais garde son lien.
 */
@Component({
  selector: 'hy-home',
  imports: [RouterLink, MatButtonModule, MatCardModule, MatIconModule, TranslocoPipe, PageHeaderComponent, StatusBadgeComponent],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HomeComponent implements OnInit {
  // Résolus à l'appel : sans client d'API (tests de routes), la tuile reste sans statut au lieu de faire échouer la page.
  private readonly injector = inject(Injector);
  private readonly names = inject(EstablishmentNamesService);
  private readonly active = inject(ActiveEstablishmentService);
  private readonly auth = inject(AuthService);

  protected readonly profileState = signal<ProfileState>('loading');
  protected readonly profileStatus = signal<string | null>(null);
  /** Vrai si le profil chargé porte une profession (un profil minimal d'invitation n'en a pas, RCT-12-19). */
  private readonly profileHasProfession = signal(false);
  protected readonly establishmentsLoaded = signal(false);

  /** Établissement actif lu dans la liste du compte (absent tant que la liste n'est pas chargée ou en cas d'erreur). */
  protected readonly summary = computed(() => this.names.summaries().find((s) => s.id === this.active.establishmentId()));
  protected readonly establishmentName = computed(() => {
    const id = this.active.establishmentId();
    return id === null ? null : this.names.nameOf(id);
  });

  /** Compte non soignant seulement (RCT-12-17) : la tuile « Mon profil » n'invite pas à créer un profil à vérifier. */
  private readonly nonClinicalOnly = computed(() => this.auth.isKeycloakEnabled() && isNonClinicalOnly(this.auth.establishments()));

  /**
   * Compte non soignant sans profil réel (aucun profil, ou profil minimal sans profession) : la tuile affiche « aucune
   * vérification nécessaire », sans badge ni invitation à créer (RCT-12-17, RCT-12-19).
   */
  protected readonly profileNotRequired = computed(
    () => this.nonClinicalOnly() && (this.profileState() === 'missing' || (this.profileState() === 'found' && !this.profileHasProfession())),
  );

  protected readonly severity = statusSeverity;

  async ngOnInit(): Promise<void> {
    await Promise.all([this.loadProfile(), this.loadEstablishments()]);
  }

  private async loadProfile(): Promise<void> {
    try {
      const profile = await this.injector.get(Api).invoke(getMyProfessionalProfile);
      this.profileStatus.set(profile.verificationStatus ?? 'draft');
      this.profileHasProfession.set(!!profile.profession);
      this.profileState.set('found');
    } catch (err) {
      this.profileState.set(err instanceof HttpErrorResponse && err.status === 404 ? 'missing' : 'error');
    }
  }

  private async loadEstablishments(): Promise<void> {
    await this.names.load();
    this.establishmentsLoaded.set(true);
  }
}
