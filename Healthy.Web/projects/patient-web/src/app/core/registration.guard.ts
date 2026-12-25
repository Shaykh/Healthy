import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { PatientSession } from './patient-session';

/** Adresse à rouvrir à la fin de l'inscription : le choix d'un créneau fait avant d'avoir un profil. */
export const RETURN_URL_KEY = 'hy.patient.returnUrl';

/** Étape de la fin d'inscription (D4, D11) : profil puis consentements. */
export type OnboardingStep = 'profile' | 'consents';

/**
 * Étape à jouer d'après l'état du compte, `null` si l'inscription est terminée. Les consentements ne redirigent que s'ils n'ont
 * jamais été accordés : un consentement retiré après l'inscription n'y renvoie pas (D4, bandeau de la coque).
 */
function pendingStep(session: PatientSession): OnboardingStep | null {
  if (!session.registered()) {
    return 'profile';
  }
  return session.consentsEverGranted() ? null : 'consents';
}

/**
 * Garde des écrans réservés à un compte dont l'inscription est terminée : sans profil ou sans consentements d'inscription, le
 * patient est renvoyé à l'étape manquante (il ne peut que rechercher, RG-009). Une lecture en échec ne bloque pas : l'écran
 * affiche lui-même l'erreur.
 */
export const registrationGuard: CanActivateFn = async (_route, state) => {
  const session = inject(PatientSession);
  const router = inject(Router);
  await session.ensureLoaded();
  const step = pendingStep(session);
  if (session.loadError() !== null || step === null) {
    return true;
  }
  if (String(state.url).startsWith('/rendez-vous')) {
    sessionStorage.setItem(RETURN_URL_KEY, state.url);
  }
  return router.parseUrl(`/onboarding/${step}`);
};

/**
 * Garde d'une étape de la fin d'inscription : accessible seulement quand c'est l'étape à jouer ; sinon renvoi vers l'étape à
 * jouer, ou vers l'accueil si l'inscription est terminée.
 */
export const onboardingGuard =
  (expected: OnboardingStep): CanActivateFn =>
  async () => {
    const session = inject(PatientSession);
    const router = inject(Router);
    await session.ensureLoaded();
    const step = pendingStep(session);
    if (session.loadError() !== null || step === expected) {
      return true;
    }
    return router.parseUrl(step === null ? '/' : `/onboarding/${step}`);
  };
