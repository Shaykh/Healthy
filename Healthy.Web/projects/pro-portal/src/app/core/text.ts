/** Texte d'un champ optionnel du contrat (les modèles générés rendent presque tout facultatif) : chaîne vide si absent. */
export function orEmpty(value: string | null | undefined): string {
  return value ?? '';
}
