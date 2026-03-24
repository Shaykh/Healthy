import { Routes } from '@angular/router';

import { AdminDashboardComponent } from './features/admin/admin-dashboard/admin-dashboard.component';
import { AdminShellComponent } from './layout/admin-shell/admin-shell.component';

export const routes: Routes = [
  {
    path: '',
    component: AdminShellComponent,
    children: [{ path: '', component: AdminDashboardComponent }],
  },
];
