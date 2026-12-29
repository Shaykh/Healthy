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
    children: [
      // Fil d'Ariane : `data.breadcrumb` porte la clé de traduction du niveau ; l'accueil et la fin d'inscription n'en ont pas.
      // Routes publiques de l'annuaire (D10, US-020 à US-026, US-028) : aucune garde, une visiteuse sans compte les ouvre
      // (c'est aussi ce qui rend une fiche partagée lisible sans compte, D11).
      { path: '', pathMatch: 'full', component: HomeComponent },
      {
        path: 'search',
        data: { breadcrumb: 'breadcrumb.search' },
        loadComponent: () => import('./features/directory/search/search.component').then((m) => m.SearchComponent),
      },
      {
        path: 'directory/professionals/:id',
        data: { breadcrumb: 'breadcrumb.professional' },
        loadComponent: () =>
          import('./features/directory/professional-profile/professional-profile.component').then((m) => m.ProfessionalProfileComponent),
      },
      {
        path: 'directory/establishments/:id',
        data: { breadcrumb: 'breadcrumb.establishment' },
        loadComponent: () =>
          import('./features/directory/establishment-profile/establishment-profile.component').then((m) => m.EstablishmentProfileComponent),
      },
      {
        path: 'coverage',
        data: { breadcrumb: 'breadcrumb.coverage' },
        loadComponent: () => import('./features/directory/cmu-coverage/cmu-coverage.component').then((m) => m.CmuCoverageComponent),
      },
      {
        // Espace réservé : connexion exigée quand Keycloak est actif (D11) ; sans Keycloak, la garde laisse passer.
        path: '',
        canActivate: [authGuard],
        children: [
          {
            path: 'favorites',
            data: { breadcrumb: 'breadcrumb.favorites' },
            loadComponent: () => import('./features/directory/favorites/favorites.component').then((m) => m.FavoritesComponent),
          },
          // Réservation, rendez-vous et notifications (itération 16) : inscription terminée ; les chemins fixes précèdent `:id`.
          {
            path: 'rendez-vous',
            data: { breadcrumb: 'breadcrumb.appointments' },
            canActivate: [registrationGuard],
            loadComponent: () => import('./features/appointments/my-appointments/my-appointments.component').then((m) => m.MyAppointmentsComponent),
          },
          {
            path: 'rendez-vous/reserver',
            data: { breadcrumb: 'breadcrumb.booking' },
            canActivate: [registrationGuard],
            loadComponent: () => import('./features/appointments/booking/booking.component').then((m) => m.BookingComponent),
          },
          {
            // Cible du lien du SMS d'offre de la liste d'attente (D12).
            path: 'rendez-vous/offre/:offerId',
            data: { breadcrumb: 'breadcrumb.offer' },
            canActivate: [registrationGuard],
            loadComponent: () => import('./features/appointments/booking/booking.component').then((m) => m.BookingComponent),
          },
          {
            path: 'rendez-vous/:id',
            data: { breadcrumb: 'breadcrumb.appointment' },
            canActivate: [registrationGuard],
            loadComponent: () => import('./features/appointments/appointment-detail/appointment-detail.component').then((m) => m.AppointmentDetailComponent),
          },
          {
            // Paiement en ligne (itération 17, D17) : adresse propre au rendez-vous, retrouvable après fermeture.
            path: 'rendez-vous/:id/paiement',
            data: { breadcrumb: 'breadcrumb.payment' },
            canActivate: [registrationGuard],
            loadComponent: () => import('./features/payments/payment/payment.component').then((m) => m.PaymentComponent),
          },
          {
            path: 'paiements',
            data: { breadcrumb: 'breadcrumb.payments' },
            canActivate: [registrationGuard],
            loadComponent: () => import('./features/payments/my-payments/my-payments.component').then((m) => m.MyPaymentsComponent),
          },
          {
            path: 'notifications',
            data: { breadcrumb: 'breadcrumb.notifications' },
            canActivate: [registrationGuard],
            loadComponent: () => import('./features/notifications/notifications.component').then((m) => m.NotificationsComponent),
          },
          {
            path: 'preferences',
            data: { breadcrumb: 'breadcrumb.preferences' },
            canActivate: [registrationGuard],
            loadComponent: () => import('./features/notifications/preferences.component').then((m) => m.PreferencesComponent),
          },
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
        ],
      },
      { path: '**', component: NotFoundComponent },
    ],
  },
];
