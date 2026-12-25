import { ChangeDetectionStrategy, Component, ElementRef, inject, Injector, signal } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';

import { AuthService } from '@healthy/shared/auth';
import { focusAfterRender } from '../../core/focus';
import { PatientSession } from '../../core/patient-session';

/**
 * Menu « Mon compte » de l'en-tête (ANO-16-005 : en-tête trop chargé) : numéro de connexion, écrans du compte (inscription terminée seulement) et
 * déconnexion. Le numéro n'est visible que menu ouvert. Même motif de divulgation que le menu du portail pro : `aria-expanded` et `aria-controls` ;
 * Échap referme et rend le focus au bouton, un lien suivi ou un clic hors du menu le referme.
 */
@Component({
  selector: 'hy-user-menu',
  imports: [RouterLink, RouterLinkActive, TranslocoPipe],
  templateUrl: './user-menu.component.html',
  styleUrl: './user-menu.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(document:click)': 'onDocumentClick($event)',
    '(keydown.escape)': 'closeAndFocusTrigger()',
  },
})
export class UserMenuComponent {
  protected readonly auth = inject(AuthService);
  protected readonly session = inject(PatientSession);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  protected readonly panelId = 'hy-user-menu-panel';
  protected readonly expanded = signal(false);
  protected readonly links = [
    { path: '/profile', label: 'shell.nav.profile' },
    { path: '/dependents', label: 'shell.nav.dependents' },
    { path: '/consents', label: 'shell.nav.consents' },
    { path: '/preferences', label: 'shell.nav.preferences' },
    { path: '/account-deletion', label: 'shell.nav.accountDeletion' },
  ];

  protected toggle(): void {
    this.expanded.update((value) => !value);
  }

  protected onDocumentClick(event: MouseEvent): void {
    if (this.expanded() && !this.host.nativeElement.contains(event.target as Node)) {
      this.expanded.set(false);
    }
  }

  protected closeAndFocusTrigger(): void {
    if (!this.expanded()) {
      return;
    }
    this.expanded.set(false);
    focusAfterRender(this.injector, this.host.nativeElement, 'button.user-menu__trigger');
  }
}
