import { Component, computed, inject, ChangeDetectionStrategy } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { startWith } from 'rxjs';

import { AuthService } from '../../core/auth/auth.service';
import { Policies } from '../../core/auth/policies';
import { TRANSLATION_STORAGE_LANG_KEY } from '../../core/i18n/transloco-app.config';
import { AppBreadcrumbComponent } from '../../core/navigation/app-breadcrumb.component';

@Component({
  selector: 'app-admin-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatButtonModule,
    MatIconModule,
    AppBreadcrumbComponent,
    TranslocoPipe,
  ],
  templateUrl: './admin-shell.component.html',
  changeDetection: ChangeDetectionStrategy.Eager,
  styleUrl: './admin-shell.component.scss',
})
export class AdminShellComponent {
  readonly auth = inject(AuthService);
  private readonly transloco = inject(TranslocoService);

  readonly activeLang = toSignal(
    this.transloco.langChanges$.pipe(startWith(this.transloco.getActiveLang())),
    { initialValue: this.transloco.getActiveLang() },
  );

  /** Mirrors Patients / Staff APIs — RequireReceptionistOrAbove. */
  readonly canAccessPatients = computed(
    () =>
      !this.auth.isKeycloakEnabled() ||
      this.auth.satisfiesPolicy(Policies.RequireReceptionistOrAbove),
  );

  readonly canAccessStaff = computed(() => this.canAccessPatients());

  onLangChange(event: Event): void {
    const v = (event.target as HTMLSelectElement).value;
    if (v === 'en' || v === 'fr') {
      localStorage.setItem(TRANSLATION_STORAGE_LANG_KEY, v);
      this.transloco.setActiveLang(v);
      document.documentElement.lang = v;
    }
  }
}
