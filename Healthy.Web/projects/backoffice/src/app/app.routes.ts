import { Routes } from '@angular/router';

import { authGuard } from './core/auth/auth.guard';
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
        path: 'access-denied',
        loadComponent: () =>
          import('./core/auth/access-denied.component').then((m) => m.AccessDeniedComponent),
      },
    ],
  },
];
