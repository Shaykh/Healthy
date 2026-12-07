import { Routes } from '@angular/router';

import { authGuard } from '@healthy/shared/auth';

import { HomeComponent } from './features/home/home.component';
import { NotFoundComponent } from './features/not-found/not-found.component';
import { ShellComponent } from './layout/shell/shell.component';

export const routes: Routes = [
  {
    path: '',
    component: ShellComponent,
    // Connexion exigée quand Keycloak est actif (D11) ; sans Keycloak, la garde laisse passer.
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', component: HomeComponent },
      { path: '**', component: NotFoundComponent },
    ],
  },
];
