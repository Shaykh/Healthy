/** Types de fichier acceptés pour un justificatif (contrat `uploadVerificationDocument`, D5). */
export const ACCEPTED_DOCUMENT_TYPES: readonly string[] = ['application/pdf', 'image/jpeg', 'image/png'];

/** Taille maximale d'un justificatif : 10 Mo (D5). */
export const MAX_DOCUMENT_BYTES = 10 * 1024 * 1024;

/** Motif de refus local d'un fichier : type non accepté, ou taille au-delà de la limite. */
export type DocumentFileProblem = 'type' | 'size';

/**
 * Vérifie un fichier avant l'envoi (le serveur revérifie le type par la signature du contenu) : retourne le motif de refus,
 * ou `null` si le fichier peut être envoyé. Un fichier vide est refusé comme un fichier de type inconnu.
 */
export function checkDocumentFile(file: Pick<File, 'type' | 'size'>): DocumentFileProblem | null {
  if (!ACCEPTED_DOCUMENT_TYPES.includes(file.type)) {
    return 'type';
  }
  return file.size > MAX_DOCUMENT_BYTES ? 'size' : null;
}
