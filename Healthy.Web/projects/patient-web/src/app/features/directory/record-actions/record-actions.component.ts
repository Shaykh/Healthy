import { ChangeDetectionStrategy, Component, computed, inject, input, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Router } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { AuthService } from '@healthy/shared/auth';

import { ActionFeedback } from '../../../core/action-feedback';
import { ActionRunner, ActionState } from '../../../core/action-runner';
import { FavoritesService } from '../../../core/favorites.service';
import { DIRECTORY_CONFIG } from '../directory-config';
import { shareUrl } from '../directory-links';

/** Paramètre d'adresse qui ramène de la connexion avec l'ajout aux favoris à terminer. */
export const FAVORITE_RETURN_PARAM = 'favorite';

/**
 * Actions d'une fiche publique : favori (US-027, RG-028) et partage par lien (US-026). Une visiteuse sans compte est invitée à se
 * connecter ; la connexion revient à la fiche avec `?favorite=add` et le favori est alors ajouté (« proposé après connexion »).
 * Les refus du serveur (limite de 50, doublon, fiche non publiée) s'affichent traduits, en haut du bloc et en notification.
 */
@Component({
  selector: 'hy-record-actions',
  imports: [MatButtonModule, TranslocoPipe],
  template: `
    <div class="record-actions">
      <button mat-flat-button type="button" class="record-actions__favorite" [disabled]="busy()" (click)="toggleFavorite()">
        {{ favoriteLabel() | transloco }}
      </button>
      <button mat-stroked-button type="button" class="record-actions__share" (click)="share()">{{ 'directory.common.copyLink' | transloco }}</button>
    </div>
    @if (error(); as message) {
      <p class="record-actions__error" role="alert">{{ message }}</p>
    }
  `,
  styles: `
    .record-actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-8);
    }

    .record-actions__error {
      margin: var(--hy-space-8) 0 0;
      padding: var(--hy-space-12) var(--hy-space-16);
      border: 1px solid var(--hy-color-danger-border);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-danger-container);
      color: var(--hy-color-danger-text);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecordActionsComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly favorites = inject(FavoritesService);
  private readonly runner = inject(ActionRunner);
  private readonly feedback = inject(ActionFeedback);
  private readonly transloco = inject(TranslocoService);
  private readonly config = inject(DIRECTORY_CONFIG);

  readonly kind = input.required<'professional' | 'establishment'>();
  readonly recordId = input.required<string>();

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly state: ActionState = { busy: this.busy, error: this.error };

  protected readonly current = computed(() => this.favorites.find(this.kind(), this.recordId()));
  protected readonly favoriteLabel = computed(() => {
    if (!this.auth.authenticated()) {
      return 'directory.common.favoriteSignIn';
    }
    return this.current() ? 'directory.common.favoriteRemove' : 'directory.common.favoriteAdd';
  });

  async ngOnInit(): Promise<void> {
    if (!this.auth.authenticated()) {
      return;
    }
    const loaded = await this.runner.run(this.state, () => this.favorites.load());
    const tree = this.router.parseUrl(this.router.url);
    if (loaded && tree.queryParams[FAVORITE_RETURN_PARAM] === 'add') {
      if (!this.current()) {
        await this.add();
      }
      delete tree.queryParams[FAVORITE_RETURN_PARAM];
      await this.router.navigateByUrl(tree, { replaceUrl: true });
    }
  }

  protected async toggleFavorite(): Promise<void> {
    if (!this.auth.authenticated()) {
      // La connexion revient à la fiche, où le favori est alors proposé de nouveau (ajouté).
      this.auth.login(`${this.router.url.split('?')[0]}?${FAVORITE_RETURN_PARAM}=add`);
      return;
    }
    const existing = this.current();
    if (existing) {
      if (await this.runner.run(this.state, () => this.favorites.remove(existing))) {
        this.feedback.success('directory.common.favoriteRemoved');
      }
      return;
    }
    await this.add();
  }

  protected async share(): Promise<void> {
    try {
      await navigator.clipboard.writeText(shareUrl(this.config.publicBaseUrl, this.kind(), this.recordId()));
      this.feedback.success('directory.common.linkCopied');
    } catch {
      this.feedback.error(this.transloco.translate('directory.common.copyFailed'));
    }
  }

  private async add(): Promise<void> {
    if (await this.runner.run(this.state, () => this.favorites.add(this.kind(), this.recordId()))) {
      this.feedback.success('directory.common.favoriteAdded');
    }
  }
}
