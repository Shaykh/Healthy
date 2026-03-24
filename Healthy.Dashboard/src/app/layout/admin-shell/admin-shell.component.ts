import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { ToastModule } from 'primeng/toast';

import { AuthService } from '../../core/auth/auth.service';
import { Policies } from '../../core/auth/policies';
import { AppBreadcrumbComponent } from '../../core/navigation/app-breadcrumb.component';

@Component({
  selector: 'app-admin-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    ButtonModule,
    ToastModule,
    AppBreadcrumbComponent,
  ],
  templateUrl: './admin-shell.component.html',
  styleUrl: './admin-shell.component.scss',
})
export class AdminShellComponent {
  readonly auth = inject(AuthService);

  /** Mirrors Patients API — RequireReceptionistOrAbove. */
  readonly canAccessPatients = computed(
    () =>
      !this.auth.isKeycloakEnabled() ||
      this.auth.satisfiesPolicy(Policies.RequireReceptionistOrAbove),
  );
}
