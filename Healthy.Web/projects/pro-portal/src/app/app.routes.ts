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
import { PAYMENT_ROLES } from './features/payments/payment-roles';
import { ShellComponent } from './layout/shell/shell.component';

/** Rôles qui lisent l'agenda (POL-153) et qui gèrent plages et blocages (POL-154). */
const AGENDA_READ_ROLES = [ESTABLISHMENT_ADMIN_ROLE, ESTABLISHMENT_PRACTITIONER_ROLE, 'secretary', 'reception', 'replacement'];
const AGENDA_MANAGE_ROLES = [ESTABLISHMENT_ADMIN_ROLE, ESTABLISHMENT_PRACTITIONER_ROLE, 'secretary'];

export const routes: Routes = [
  {
    path: '',
    component: ShellComponent,
    // Connexion exigée quand Keycloak est actif (D11) ; sans Keycloak, la garde laisse passer.
    canActivate: [authGuard],
    children: [
      // Fil d'Ariane (RCT-12-12) : `data.breadcrumb` porte la clé de traduction du niveau ; l'accueil n'en a pas.
      { path: '', pathMatch: 'full', component: HomeComponent },
      {
        path: 'profile',
        data: { breadcrumb: 'breadcrumb.profile' },
        loadComponent: () => import('./features/profile/profile.component').then((m) => m.ProfileComponent),
      },
      {
        path: 'establishment',
        data: { breadcrumb: 'breadcrumb.establishment' },
        children: [
          {
            path: '',
            pathMatch: 'full',
            // Vue d'administration ou vue de membre selon le rôle dans l'établissement actif (RCT-12-15).
            loadComponent: () => import('./features/establishment/member/establishment-page.component').then((m) => m.EstablishmentPageComponent),
          },
          // Membres et paramètres : réservés à l'`establishment_admin` de l'établissement actif (D16).
          {
            path: 'members',
            data: { breadcrumb: 'breadcrumb.members' },
            canActivate: [establishmentAdminGuard],
            loadComponent: () => import('./features/establishment/members/members.component').then((m) => m.MembersComponent),
          },
          {
            // Actes : l'administrateur (tous) et le praticien (les siens, POL-141 `own-agenda`, REV-12-002).
            path: 'acts',
            data: { breadcrumb: 'breadcrumb.acts' },
            canActivate: [establishmentRoleGuard([ESTABLISHMENT_ADMIN_ROLE, ESTABLISHMENT_PRACTITIONER_ROLE])],
            loadComponent: () => import('./features/establishment/acts/acts.component').then((m) => m.ActsComponent),
          },
          {
            path: 'settings',
            data: { breadcrumb: 'breadcrumb.settings' },
            canActivate: [establishmentAdminGuard],
            loadComponent: () => import('./features/establishment/settings/settings.component').then((m) => m.SettingsComponent),
          },
        ],
      },
      {
        // Agenda (US-041) : lecture pour tous les rôles de l'agenda (POL-153) ; Disponibilités (US-039, US-040) pour ceux qui gèrent (POL-154).
        path: 'agenda',
        data: { breadcrumb: 'breadcrumb.agenda' },
        canActivate: [establishmentRoleGuard(AGENDA_READ_ROLES)],
        children: [
          {
            path: '',
            pathMatch: 'full',
            loadComponent: () => import('./features/agenda/agenda/agenda.component').then((m) => m.AgendaComponent),
          },
          {
            path: 'availability',
            data: { breadcrumb: 'breadcrumb.availability' },
            canActivate: [establishmentRoleGuard(AGENDA_MANAGE_ROLES)],
            loadComponent: () => import('./features/agenda/availability/availability.component').then((m) => m.AvailabilityComponent),
          },
        ],
      },
      {
        // Paiements de l'établissement et remboursements (US-068, POL-162).
        path: 'payments',
        data: { breadcrumb: 'breadcrumb.payments' },
        canActivate: [establishmentRoleGuard(PAYMENT_ROLES)],
        loadComponent: () => import('./features/payments/payments.component').then((m) => m.PaymentsComponent),
      },
      {
        path: 'invitation/:token',
        data: { breadcrumb: 'breadcrumb.invitation' },
        loadComponent: () => import('./features/invitation/invitation.component').then((m) => m.InvitationComponent),
      },
      { path: '**', component: NotFoundComponent, data: { breadcrumb: 'breadcrumb.notFound' } },
    ],
  },
];
