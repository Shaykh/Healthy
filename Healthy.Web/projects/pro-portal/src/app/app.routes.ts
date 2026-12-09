import { Routes } from '@angular/router';

import { authGuard } from '@healthy/shared/auth';
import {
  ESTABLISHMENT_ADMIN_ROLE,
  ESTABLISHMENT_PRACTITIONER_ROLE,
  establishmentAdminGuard,
  establishmentRoleGuard,
} from '@healthy/shared/establishment';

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
      {
        path: 'profile',
        loadComponent: () => import('./features/profile/profile.component').then((m) => m.ProfileComponent),
      },
      {
        path: 'establishment',
        children: [
          {
            path: '',
            pathMatch: 'full',
            loadComponent: () => import('./features/establishment/establishment.component').then((m) => m.EstablishmentComponent),
          },
          // Membres et paramètres : réservés à l'`establishment_admin` de l'établissement actif (D16).
          {
            path: 'members',
            canActivate: [establishmentAdminGuard],
            loadComponent: () => import('./features/establishment/members/members.component').then((m) => m.MembersComponent),
          },
          {
            // Actes : l'administrateur (tous) et le praticien (les siens, POL-141 `own-agenda`, REV-12-002).
            path: 'acts',
            canActivate: [establishmentRoleGuard([ESTABLISHMENT_ADMIN_ROLE, ESTABLISHMENT_PRACTITIONER_ROLE])],
            loadComponent: () => import('./features/establishment/acts/acts.component').then((m) => m.ActsComponent),
          },
          {
            path: 'settings',
            canActivate: [establishmentAdminGuard],
            loadComponent: () => import('./features/establishment/settings/settings.component').then((m) => m.SettingsComponent),
          },
        ],
      },
      {
        path: 'invitation/:token',
        loadComponent: () => import('./features/invitation/invitation.component').then((m) => m.InvitationComponent),
      },
      { path: '**', component: NotFoundComponent },
    ],
  },
];
