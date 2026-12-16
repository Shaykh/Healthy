import { mergeTranslations } from '@healthy/shared/i18n';

import enPortal from '../../../public/i18n/en.json';
import enShared from '../../../../shared/i18n/assets/en.json';

/** Dictionnaire anglais complet des tests d'écrans : traductions partagées (dont `errors.*`) fusionnées avec celles de patient-web. */
export const EN = mergeTranslations(enShared, enPortal);

/** Messages d'erreur traduits (sous-arbre `errors` du catalogue partagé), typés pour les assertions. */
export const ERR = enShared.errors;

/** Traductions anglaises propres à patient-web (typées), pour les assertions de texte. */
export const T = enPortal;

/** Traductions anglaises partagées (typées), pour les assertions de texte (`httpError`, `errors`). */
export const SHARED = enShared;
