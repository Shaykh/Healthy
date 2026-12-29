import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, Injector, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { startWith } from 'rxjs';

import { AccountMenuComponent, AuthService } from '@healthy/shared/auth';
import { TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';
import { NoticeComponent } from '@healthy/shared/ui';

import { clearBookingStorage } from '../../core/booking-storage';
import { focusAfterRender } from '../../core/focus';
import { NotificationWatch } from '../../core/notification-watch';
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
  host: {
    '(document:click)': 'onDocumentClick($event)',
    '(keydown.escape)': 'closeMenuAndFocusTrigger()',
  },
})
export class ShellComponent implements OnInit {
  private readonly transloco = inject(TranslocoService);
  protected readonly auth = inject(AuthService);
  protected readonly session = inject(PatientSession);
  private readonly watch = inject(NotificationWatch);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly injector = inject(Injector);

  /** Menu des liens sous 40rem (ANO-16-010) ; au-delà, les liens restent affichés et le bouton est masqué. */
  protected readonly menuOpen = signal(false);

  protected readonly unread = this.watch.unread;
  /** Pastille : « 99+ » au-delà, le nombre exact restant lu par les lecteurs d'écran. */
  protected readonly unreadBadge = computed(() => (this.unread() > 99 ? '99+' : String(this.unread())));

  readonly activeLang = toSignal(
    this.transloco.langChanges$.pipe(startWith(this.transloco.getActiveLang())),
    { initialValue: this.transloco.getActiveLang() },
  );

  readonly year = new Date().getFullYear();

  constructor() {
    // Le suivi des notifications commence avec l'inscription terminée (ANO-17-006).
    effect(() => {
      if (this.session.complete()) {
        this.watch.start();
      }
    });
  }

  /** Lit l'état du compte pour la navigation et le bandeau d'annulation, une fois connecté. Sans session, les restes d'une réservation interrompue sont effacés. */
  ngOnInit(): void {
    if (this.auth.authenticated()) {
      void this.session.ensureLoaded();
    } else if (this.auth.isKeycloakEnabled()) {
      clearBookingStorage();
    }
  }

  protected toggleMenu(): void {
    this.menuOpen.update((open) => !open);
  }

  /** Un lien suivi ou un clic hors du menu et de son bouton le referme. */
  protected onDocumentClick(event: MouseEvent): void {
    const target = event.target as Element;
    if (this.menuOpen() && !target.closest('.shell__menu-button') && (!target.closest('.shell__menu') || target.closest('a'))) {
      this.menuOpen.set(false);
    }
  }

  protected closeMenuAndFocusTrigger(): void {
    if (!this.menuOpen()) {
      return;
    }
    this.menuOpen.set(false);
    focusAfterRender(this.injector, this.host, 'button.shell__menu-button');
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
