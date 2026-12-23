import { ChangeDetectionStrategy, Component, ElementRef, inject, Injector, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { startWith } from 'rxjs';

import { AuthService } from '@healthy/shared/auth';
import { TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';
import { focusAfterRender } from '../../core/focus';

/**
 * Menu utilisateur de l'en-tête du portail pro (retour de recette de l'itération 15 : en-tête trop chargé). Un bouton affiche le nom de l'utilisateur
 * (« Mon compte » sans session) et déroule un panneau qui regroupe l'identité, le choix de la langue et la déconnexion (ou la connexion sans session).
 * Sans Keycloak (développement), le panneau ne propose que la langue. Motif de divulgation : `aria-expanded` et `aria-controls` sur le bouton ; Échap
 * referme le panneau et rend le focus au bouton, un clic hors du menu le referme.
 */
@Component({
  selector: 'hy-user-menu',
  imports: [TranslocoPipe],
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
  private readonly transloco = inject(TranslocoService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  protected readonly panelId = 'hy-user-menu-panel';
  protected readonly expanded = signal(false);

  protected readonly activeLang = toSignal(this.transloco.langChanges$.pipe(startWith(this.transloco.getActiveLang())), {
    initialValue: this.transloco.getActiveLang(),
  });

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

  protected onLangChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    if (value === 'en' || value === 'fr') {
      localStorage.setItem(TRANSLATION_STORAGE_LANG_KEY, value);
      this.transloco.setActiveLang(value);
      document.documentElement.lang = value;
    }
  }
}
