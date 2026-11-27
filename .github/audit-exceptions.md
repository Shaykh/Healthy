# Exceptions d'audit des dépendances

Liste des avis de sécurité (GHSA ou CVE) de niveau **High** ou **Critical** tolérés par le job `audit` de la CI (décisions D9 et D34 de l'itération 06). Le script `.github/scripts/check-audit.sh` lit le tableau ci-dessous.

Règles :

- une exception couvre un avis **pour un package** donné (colonnes 1 et 2, sans tenir compte de la casse) ;
- une justification est obligatoire (exploitabilité, absence de correctif, mesure compensatoire) ;
- la **date de réexamen** (`AAAA-MM-JJ`) est obligatoire : passée cette date, l'exception **ne s'applique plus** et le job échoue de nouveau tant que l'avis n'est pas corrigé ou l'exception renouvelée par une revue ;
- toute ligne du tableau dont la dernière colonne n'est pas une date est ignorée (en-tête, séparateur).

| Avis | Package | Justification | Réexamen |
| --- | --- | --- | --- |

**Aucune exception active au 27/11/2026** (itération 07, Task 10 : les avis npm ont été corrigés par la montée d'Angular 22, le retrait de Karma et une mise à jour du `package-lock.json` ; `npm audit` : 0 vulnérabilité). Toute nouvelle exception reçoit une ligne du tableau ci-dessus, avec justification et date de réexamen.
