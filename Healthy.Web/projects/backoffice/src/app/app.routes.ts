import { Routes } from '@angular/router';

import { authGuard } from '@healthy/shared/auth';
import { Policies } from './core/auth/policies';
import { policyGuard } from './core/auth/policy.guard';
import { AdminDashboardComponent } from './features/admin/admin-dashboard/admin-dashboard.component';
import { AdminShellComponent } from './layout/admin-shell/admin-shell.component';

export const routes: Routes = [
  {
    path: '',
    component: AdminShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', component: AdminDashboardComponent },
      {
        path: 'patients',
        canActivate: [policyGuard(Policies.RequireReceptionistOrAbove)],
        loadComponent: () =>
          import('./features/patients/patient-list/patient-list.component').then(
            (m) => m.PatientListComponent,
          ),
      },
      {
        path: 'patients/:id',
        canActivate: [policyGuard(Policies.RequireReceptionistOrAbove)],
        loadComponent: () =>
          import('./features/patients/patient-detail/patient-detail.component').then(
            (m) => m.PatientDetailComponent,
          ),
      },
      {
        path: 'staff',
        canActivate: [policyGuard(Policies.RequireReceptionistOrAbove)],
        loadComponent: () =>
          import('./features/staff/staff-list/staff-list.component').then((m) => m.StaffListComponent),
      },
      {
        path: 'staff/:id',
        canActivate: [policyGuard(Policies.RequireReceptionistOrAbove)],
        loadComponent: () =>
          import('./features/staff/staff-detail/staff-detail.component').then(
            (m) => m.StaffDetailComponent,
          ),
      },
      {
        path: 'verifications',
        canActivate: [policyGuard(Policies.RequireVerifier)],
        loadComponent: () =>
          import('./features/verifications/verification-list/verification-list.component').then(
            (m) => m.VerificationListComponent,
          ),
      },
      {
        path: 'verifications/:kind/:id',
        canActivate: [policyGuard(Policies.RequireVerifier)],
        loadComponent: () =>
          import('./features/verifications/verification-detail/verification-detail.component').then(
            (m) => m.VerificationDetailComponent,
          ),
      },
      {
        path: 'suspensions',
        canActivate: [policyGuard(Policies.RequirePlatformAdmin)],
        loadComponent: () =>
          import('./features/suspensions/suspension-search/suspension-search.component').then(
            (m) => m.SuspensionSearchComponent,
          ),
      },
      {
        path: 'referentials',
        canActivate: [policyGuard(Policies.RequirePlatformAdmin)],
        loadComponent: () =>
          import('./features/referentials/referential-list/referential-list.component').then(
            (m) => m.ReferentialListComponent,
          ),
      },
      {
        path: 'coverage',
        canActivate: [policyGuard(Policies.RequirePlatformAdmin)],
        loadComponent: () =>
          import('./features/coverage-catalog/coverage-catalog-page/coverage-catalog-page.component').then(
            (m) => m.CoverageCatalogPageComponent,
          ),
      },
      {
        path: 'payments',
        canActivate: [policyGuard(Policies.RequirePlatformAdmin)],
        loadComponent: () =>
          import('./features/payments/platform-payment-list/platform-payment-list.component').then(
            (m) => m.PlatformPaymentListComponent,
          ),
      },
      {
        path: 'payments/:id',
        canActivate: [policyGuard(Policies.RequirePlatformAdmin)],
        loadComponent: () =>
          import('./features/payments/platform-payment-detail/platform-payment-detail.component').then(
            (m) => m.PlatformPaymentDetailComponent,
          ),
      },
      {
        path: 'support',
        canActivate: [policyGuard(Policies.RequireSupport)],
        loadComponent: () =>
          import('./features/support/support-search/support-search.component').then(
            (m) => m.SupportSearchComponent,
          ),
      },
      {
        path: 'access-denied',
        loadComponent: () =>
          import('./core/auth/access-denied.component').then((m) => m.AccessDeniedComponent),
      },
    ],
  },
];
