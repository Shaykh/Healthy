import { mergeTranslations } from '@healthy/shared/i18n';

import enPortal from '../../../public/i18n/en.json';
import enShared from '../../../../shared/i18n/assets/en.json';

/** Dictionnaire anglais complet des tests d'écrans : traductions partagées (dont `errors.*`) fusionnées avec celles de pro-portal. */
export const EN = mergeTranslations(enShared, enPortal);

/** Messages d'erreur traduits (sous-arbre `errors` du catalogue partagé), typés pour les assertions. */
export const ERR = enShared.errors;

/** Libellés traduits des pièces justificatives (sous-arbre `documentKinds` du catalogue partagé). */
export const DOCUMENT_KINDS = enShared.documentKinds;

/** Traductions anglaises propres à pro-portal (typées), pour les assertions de texte. */
export const T = enPortal;

/** Traductions anglaises partagées (typées), pour les assertions de texte (`ui`, `httpError`). */
export const SHARED = enShared;
