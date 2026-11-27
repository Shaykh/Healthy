# Exceptions d'audit des dépendances

Liste des avis de sécurité (GHSA ou CVE) de niveau **High** ou **Critical** tolérés par le job `audit` de la CI (décisions D9 et D34 de l'itération 06). Le script `.github/scripts/check-audit.sh` lit le tableau ci-dessous.

Règles :

- une exception couvre un avis **pour un package** donné (colonnes 1 et 2, sans tenir compte de la casse) ;
- une justification est obligatoire (exploitabilité, absence de correctif, mesure compensatoire) ;
- la **date de réexamen** (`AAAA-MM-JJ`) est obligatoire : passée cette date, l'exception **ne s'applique plus** et le job échoue de nouveau tant que l'avis n'est pas corrigé ou l'exception renouvelée par une revue ;
- toute ligne du tableau dont la dernière colonne n'est pas une date est ignorée (en-tête, séparateur).

| Avis | Package | Justification | Réexamen |
| --- | --- | --- | --- |
| GHSA-3jxr-9vmj-r5cp | brace-expansion | Dépendance d'exécution ; aucune entrée non fiable traitée par ce composant dans le Dashboard ; correctif par la montée Angular 19 vers 22 (itération 07) | 2026-12-31 |
| GHSA-6j4f-fj2g-mc7p | brace-expansion | Dépendance d'exécution ; aucune entrée non fiable traitée par ce composant dans le Dashboard ; correctif par la montée Angular 19 vers 22 (itération 07) | 2026-12-31 |
| GHSA-mh99-v99m-4gvg | brace-expansion | Dépendance d'exécution ; aucune entrée non fiable traitée par ce composant dans le Dashboard ; correctif par la montée Angular 19 vers 22 (itération 07) | 2026-12-31 |
| GHSA-qhr7-859c-m2p7 | brace-expansion | Dépendance d'exécution ; aucune entrée non fiable traitée par ce composant dans le Dashboard ; correctif par la montée Angular 19 vers 22 (itération 07) | 2026-12-31 |
| GHSA-rgw5-rvv9-x895 | brace-expansion | Dépendance d'exécution ; aucune entrée non fiable traitée par ce composant dans le Dashboard ; correctif par la montée Angular 19 vers 22 (itération 07) | 2026-12-31 |
| GHSA-2gc4-cqfq-p2gv | engine.io | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-gr94-w7qr-f4j3 | engine.io | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-r635-g3xr-vw7x | engine.io | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-4c8g-83qw-93j6 | fast-uri | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-7p8r-x3mc-p8w7 | fast-uri | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-f65p-4m7j-42xc | fast-uri | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-jqff-g426-hqxp | fast-uri | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-q3j6-qgpj-74h6 | fast-uri | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-qw65-cvwx-89v3 | fast-uri | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-v2hh-gcrm-f6hx | fast-uri | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-v39h-62p7-jpjc | fast-uri | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-v56q-mh7h-f735 | immutable | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-xvcm-6775-5m9r | immutable | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-r5fr-rjxr-66jc | lodash | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-2m8v-j782-fhvr | socket.io-parser | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-68fv-2mgg-jv7q | source-map-js | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-ph9p-34f9-6g65 | tmp | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
| GHSA-96hv-2xvq-fx4p | ws | Outillage de build, de test ou de développement (devDependencies), absent de l'image du Dashboard (fichiers statiques servis par nginx) et exécuté sur le seul code du dépôt ; correctif par la montée Angular 19 vers 22 (itération 07) | 2027-01-31 |
