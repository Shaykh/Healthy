import { Provider } from '@angular/core';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS } from '@angular/material/form-field';

/**
 * Champs de formulaire Material du Dashboard : contour et hauteur dynamique (pas de ligne réservée aux messages d'erreur).
 * À déclarer dans `providers` des composants qui utilisent `mat-form-field` (et non globalement : l'import du jeton dans
 * `app.config.ts` ramènerait le champ de formulaire dans le bundle initial).
 */
export const FORM_FIELD_DEFAULTS: Provider = {
  provide: MAT_FORM_FIELD_DEFAULT_OPTIONS,
  useValue: { appearance: 'outline', subscriptSizing: 'dynamic' },
};
