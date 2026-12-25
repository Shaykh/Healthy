import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnInit } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { startWith } from 'rxjs';

import { AccountMenuComponent, AuthService } from '@healthy/shared/auth';
import { TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';
import { NoticeComponent } from '@healthy/shared/ui';

import { PatientSession } from '../../core/patient-session';
import { RouteBreadcrumbComponent } from '../breadcrumb/route-breadcrumb.component';
import { UserMenuComponent } from '../user-menu/user-menu.component';

/**
 * Coque de patient-web : en-tête (logo Seneya, annuaire, rendez-vous et notifications une fois l'inscription terminée, sélecteur de
 * langue, menu « Mon compte » ou bouton de connexion), bandeau « suppression annulée » (une fois par date, D10), bandeau « consentement retiré » (D4), fil d'Ariane, contenu de la route, pied de page.
 */
@Component({
  selector: 'hy-shell',
  imports: [DatePipe, MatButtonModule, RouterOutlet, RouterLink, RouterLinkActive, TranslocoPipe, AccountMenuComponent, NoticeComponent, RouteBreadcrumbComponent, UserMenuComponent],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent implements OnInit {
  private readonly transloco = inject(TranslocoService);
  protected readonly auth = inject(AuthService);
  protected readonly session = inject(PatientSession);

  readonly activeLang = toSignal(
    this.transloco.langChanges$.pipe(startWith(this.transloco.getActiveLang())),
    { initialValue: this.transloco.getActiveLang() },
  );

  readonly year = new Date().getFullYear();

  /** Lit l'état du compte pour la navigation et le bandeau d'annulation, une fois connecté. */
  ngOnInit(): void {
    if (this.auth.authenticated()) {
      void this.session.ensureLoaded();
    }
  }

  onLangChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    if (value === 'en' || value === 'fr') {
      localStorage.setItem(TRANSLATION_STORAGE_LANG_KEY, value);
      this.transloco.setActiveLang(value);
      document.documentElement.lang = value;
    }
  }
}
