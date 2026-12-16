import { PatientProfile, PatientProfileInput } from '@healthy/shared/api';

/**
 * Corps de `updateMyPatientProfile` reconstruit depuis le profil lu : l'écriture remplace tout le profil, les écrans ne
 * modifient qu'une partie des champs (le téléphone, repris du compte, n'est jamais envoyé).
 */
export function toProfileInput(profile: PatientProfile, changes: Partial<PatientProfileInput> = {}): PatientProfileInput {
  return {
    firstName: profile.firstName as string,
    lastName: profile.lastName as string,
    dateOfBirth: profile.dateOfBirth as string,
    gender: profile.gender,
    address: profile.address,
    communeCode: profile.communeCode,
    email: profile.email,
    emergencyContact: profile.emergencyContact,
    coverages: profile.coverages,
    ...changes,
  };
}
