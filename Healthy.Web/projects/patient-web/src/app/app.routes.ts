import { Routes } from '@angular/router';

import { authGuard } from '@healthy/shared/auth';

import { onboardingGuard, registrationGuard } from './core/registration.guard';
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
      // Fil d'Ariane : `data.breadcrumb` porte la clé de traduction du niveau ; l'accueil et la fin d'inscription n'en ont pas.
      { path: '', pathMatch: 'full', component: HomeComponent },
      {
        // Fin d'inscription (D4, D11) : profil puis consentements, avant l'accès au reste.
        path: 'onboarding',
        children: [
          { path: '', pathMatch: 'full', redirectTo: 'profile' },
          {
            path: 'profile',
            canActivate: [onboardingGuard('profile')],
            loadComponent: () => import('./features/onboarding/onboarding-profile.component').then((m) => m.OnboardingProfileComponent),
          },
          {
            path: 'consents',
            canActivate: [onboardingGuard('consents')],
            loadComponent: () => import('./features/onboarding/onboarding-consents.component').then((m) => m.OnboardingConsentsComponent),
          },
        ],
      },
      {
        path: 'profile',
        data: { breadcrumb: 'breadcrumb.profile' },
        canActivate: [registrationGuard],
        loadComponent: () => import('./features/profile/profile.component').then((m) => m.ProfileComponent),
      },
      {
        path: 'dependents',
        data: { breadcrumb: 'breadcrumb.dependents' },
        canActivate: [registrationGuard],
        loadComponent: () => import('./features/dependents/dependents.component').then((m) => m.DependentsComponent),
      },
      {
        path: 'consents',
        data: { breadcrumb: 'breadcrumb.consents' },
        canActivate: [registrationGuard],
        loadComponent: () => import('./features/consents/consents.component').then((m) => m.ConsentsComponent),
      },
      {
        path: 'account-deletion',
        data: { breadcrumb: 'breadcrumb.accountDeletion' },
        canActivate: [registrationGuard],
        loadComponent: () => import('./features/account-deletion/account-deletion.component').then((m) => m.AccountDeletionComponent),
      },
      { path: '**', component: NotFoundComponent },
    ],
  },
];
